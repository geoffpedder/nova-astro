using System.Text.Json;
using Microsoft.Extensions.Options;
using Nova.Core.Equipment;

namespace Nova.Server.Services;

/// <param name="Present">The driver lists this wheel now (connected or not); otherwise it's only remembered.</param>
/// <param name="Names">By slot (index 0 = slot 1).</param>
public sealed record FilterWheelNames(string Wheel, bool Present, bool Connected, IReadOnlyList<string> Names);

/// <summary>
/// Filter names, kept by NOVA as well as by the wheel's driver, so they can be set up (and used in the Plan tab and for
/// focus offsets) with the wheel away. Whenever a wheel connects it's given the names saved here; with none saved yet,
/// NOVA takes the driver's. Renamed in the driver's own settings while connected, NOVA follows. A rename (here or
/// there) carries over to the focus offsets, which are kept by filter name. Saved in filter-names.indi.json.
/// </summary>
public sealed class FilterNameService
{
    public const int MaxSlots = 32;
    public const int MaxNameLength = 32;
    // Drivers load their own saved names just after connecting: let that happen before giving them NOVA's.
    private static readonly TimeSpan ConnectSettle = TimeSpan.FromSeconds(3);
    // After sending names, the driver's echo may lag a little: don't mistake the old ones for a rename.
    private static readonly TimeSpan PushSettle = TimeSpan.FromSeconds(5);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly EquipmentService _equipment;
    private readonly FocusOffsetService _offsets;
    private readonly ActivityLog _log;
    private readonly string _file;
    private readonly object _sync = new();
    private readonly Dictionary<string, List<string>> _wheels;
    // Per connected wheel: when NOVA first saw it connected, and when it last sent (or agreed on) its names.
    private readonly Dictionary<string, DateTime> _connectedSince = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTime> _settled = new(StringComparer.Ordinal);
    private readonly HashSet<string> _pushing = new(StringComparer.Ordinal);

    /// <summary>For tests: what "now" is.</summary>
    public Func<DateTime> Clock { get; init; } = () => DateTime.UtcNow;

    public FilterNameService(EquipmentService equipment, FocusOffsetService offsets, IOptions<NovaOptions> options, ActivityLog log)
    {
        _equipment = equipment;
        _offsets = offsets;
        _log = log;
        // Per backend, like the device choices, so the simulator's wheel doesn't turn up among the real ones.
        _file = Path.Combine(options.Value.ResolveConfigDirectory(), $"filter-names.{options.Value.Backend.ToLowerInvariant()}.json");
        _wheels = Load();
        equipment.DevicesChanged += (_, _) => Sync();
    }

    /// <summary>Every wheel that's present or has saved names.</summary>
    public IReadOnlyList<FilterWheelNames> All
    {
        get
        {
            Sync();
            var wheels = _equipment.VisibleDevices.Where(d => d.Kinds.Contains(DeviceKind.FilterWheel)).ToList();
            var others = _equipment.Provider.Devices.Select(d => d.Name).Except(wheels.Select(w => w.Name)).ToHashSet();
            Dictionary<string, List<string>> saved;
            lock (_sync) saved = _wheels.ToDictionary(w => w.Key, w => w.Value.ToList());
            return wheels.Select(w => w.Name).Union(saved.Keys.Where(k => !others.Contains(k))).Order().Select(name =>
            {
                var connected = wheels.Any(w => w.Name == name && w.IsConnected);
                var live = connected && _equipment.Provider.GetFilterWheel(name) is { SlotCount: > 0 } wheel ? wheel.Names : null;
                // Until NOVA has given a just-connected wheel its names, show the saved ones rather than the driver's.
                // With none saved for a wheel that isn't connected, whatever its driver lists (often nothing until it connects).
                var listed = _equipment.Provider.GetFilterWheel(name) is { SlotCount: > 0 } any ? any.Names : [];
                var names = saved.TryGetValue(name, out var mine) && (live is null || !IsSettled(name)) ? mine : live ?? mine ?? listed;
                return new FilterWheelNames(name, wheels.Any(w => w.Name == name), connected, names);
            }).ToList();
        }
    }

    /// <summary>
    /// Renames a wheel's filters, one name per slot. With the wheel connected they go to its driver now, and the
    /// number of slots must be the wheel's; otherwise they're saved for when it connects.
    /// </summary>
    public async Task SetNamesAsync(string wheel, IReadOnlyList<string> names, CancellationToken ct)
    {
        var name = wheel?.Trim() ?? "";
        if (name.Length == 0) throw new ArgumentException("Which filter wheel?");
        var clean = Check(names);
        var device = _equipment.Provider.GetFilterWheel(name) is { IsConnected: true } connected ? connected : null;
        if (device is not null && device.SlotCount > 0 && device.SlotCount != clean.Count)
            throw new ArgumentException($"{name} has {device.SlotCount} slots, so it needs {device.SlotCount} names");

        List<string>? old;
        lock (_sync)
        {
            old = _wheels.GetValueOrDefault(name);
            _wheels[name] = clean;
            // Now, so the status loop doesn't take the driver's old names for a rename meanwhile.
            if (device is not null) _pushing.Add(name);
        }
        Save();
        if (old is not null) CarryOver(old, clean);
        _log.Info($"{name}: filters {string.Join(", ", clean)}");
        if (device is not null && !await PushAsync(device, clean, ct, announce: false))
            throw new ArgumentException($"Saved, but {name} didn't take the names: they'll be sent again when it next connects");
    }

    /// <summary>Forgets a wheel that isn't here.</summary>
    public void Forget(string wheel)
    {
        if (_equipment.Provider.Devices.Any(d => d.Name == wheel))
            throw new ArgumentException($"{wheel} is here: only a wheel that's away can be forgotten");
        lock (_sync)
            if (!_wheels.Remove(wheel)) throw new ArgumentException($"There's no filter wheel '{wheel}'");
        Save();
        _log.Info($"{wheel}: filter names forgotten");
    }

    private static List<string> Check(IReadOnlyList<string> names)
    {
        if (names is null || names.Count == 0) throw new ArgumentException("A wheel needs at least one filter");
        if (names.Count > MaxSlots) throw new ArgumentException($"At most {MaxSlots} filters");
        var clean = names.Select(n => n?.Trim() ?? "").ToList();
        if (clean.Any(n => n.Length == 0)) throw new ArgumentException("Every slot needs a name");
        if (clean.Any(n => n.Length > MaxNameLength)) throw new ArgumentException($"Filter names can be at most {MaxNameLength} characters");
        if (clean.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new ArgumentException($"Two filters are called '{twice.Key}': sequences and focus offsets go by name");
        return clean;
    }

    private bool IsSettled(string wheel)
    {
        lock (_sync) return _settled.ContainsKey(wheel);
    }

    /// <summary>
    /// For each connected wheel, once it has settled: gives it NOVA's names, or takes its own when NOVA has none; after
    /// that, follows renames made in the driver.
    /// </summary>
    private void Sync()
    {
        var now = Clock();
        var connected = _equipment.Provider.Devices
            .Where(d => d.IsConnected && d.Kinds.Contains(DeviceKind.FilterWheel))
            .Select(d => d.Name)
            .ToHashSet(StringComparer.Ordinal);

        List<(IFilterWheel Wheel, List<string> Names)> push = [];
        List<(string Wheel, List<string> Old, List<string> New)> adopted = [];
        lock (_sync)
        {
            foreach (var gone in _connectedSince.Keys.Where(k => !connected.Contains(k)).ToList())
            {
                _connectedSince.Remove(gone);
                _settled.Remove(gone);
            }
            foreach (var name in connected)
            {
                if (!_connectedSince.TryGetValue(name, out var since)) _connectedSince[name] = since = now;
                if (_pushing.Contains(name) || now - since < ConnectSettle) continue;
                if (_equipment.Provider.GetFilterWheel(name) is not { SlotCount: > 0 } wheel || wheel.Names.Count != wheel.SlotCount) continue;
                var live = wheel.Names.ToList();
                var mine = _wheels.GetValueOrDefault(name);

                if (!_settled.TryGetValue(name, out var settledAt))
                {
                    if (mine is null)
                    {
                        _wheels[name] = live; // first time: the driver's names
                        adopted.Add((name, [], live));
                        _settled[name] = now;
                    }
                    else
                    {
                        // A different number of slots (another wheel under the same name): NOVA's names where they
                        // fit, the driver's for the rest.
                        var wanted = Enumerable.Range(0, live.Count).Select(i => i < mine.Count ? mine[i] : live[i]).ToList();
                        if (wanted.SequenceEqual(live)) _settled[name] = now;
                        else
                        {
                            _pushing.Add(name);
                            push.Add((wheel, wanted));
                        }
                        if (!wanted.SequenceEqual(mine)) _wheels[name] = wanted;
                    }
                }
                else if (mine is not null && !live.SequenceEqual(mine) && now - settledAt >= PushSettle)
                {
                    _wheels[name] = live; // renamed in the driver's own settings
                    adopted.Add((name, mine, live));
                    _settled[name] = now;
                }
            }
        }

        if (adopted.Count > 0) Save();
        foreach (var (wheel, old, names) in adopted)
        {
            if (old.Count == 0) continue;
            CarryOver(old, names);
            _log.Info($"{wheel}: filters renamed in its driver: {string.Join(", ", names)}");
        }
        foreach (var (wheel, names) in push)
            _ = PushAsync(wheel, names, CancellationToken.None);
    }

    private async Task<bool> PushAsync(IFilterWheel wheel, List<string> names, CancellationToken ct, bool announce = true)
    {
        lock (_sync) _pushing.Add(wheel.Name);
        try
        {
            if (!wheel.Names.SequenceEqual(names))
            {
                await wheel.SetNamesAsync(names, ct);
                if (announce) _log.Info($"{wheel.Name}: given its filter names ({string.Join(", ", names)})");
            }
            lock (_sync) _settled[wheel.Name] = Clock();
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Warn($"Couldn't give {wheel.Name} its filter names: {ex.Message}");
            // Leave it unsettled: tried again at the next connection, not over and over now.
            lock (_sync) _settled[wheel.Name] = DateTime.MaxValue;
            return false;
        }
        finally
        {
            lock (_sync) _pushing.Remove(wheel.Name);
        }
    }

    /// <summary>Focus offsets are kept by filter name: renaming slot by slot takes them along.</summary>
    private void CarryOver(List<string> old, List<string> names)
    {
        var renames = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < Math.Min(old.Count, names.Count); i++)
            if (old[i] != names[i]) renames[old[i]] = names[i];
        if (renames.Count > 0) _offsets.RenameFilters(renames);
    }

    private Dictionary<string, List<string>> Load()
    {
        try
        {
            if (!File.Exists(_file)) return new(StringComparer.Ordinal);
            var saved = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(_file), Json);
            return new(saved ?? [], StringComparer.Ordinal);
        }
        catch (Exception ex)
        {
            _log.Warn($"Ignoring unreadable {_file}: {ex.Message}");
            return new(StringComparer.Ordinal);
        }
    }

    private void Save()
    {
        try
        {
            string json;
            lock (_sync) json = JsonSerializer.Serialize(_wheels, Json);
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, json);
        }
        catch (Exception ex)
        {
            _log.Error($"Could not save filter names to {_file}", ex);
        }
    }
}
