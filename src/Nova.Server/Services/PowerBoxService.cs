using System.Text.Json;
using Microsoft.Extensions.Options;
using Nova.Core.Equipment;

namespace Nova.Server.Services;

/// <param name="Keep">Always on: it can't be switched off from NOVA until that's undone.</param>
public sealed record PowerOutputStatus(string Id, string Name, bool On, double? Amps, bool Keep);

/// <param name="Locked">Why the outputs can't be switched now (a plan is running), or null. Dew heaters always can.</param>
public sealed record PowerBoxStatus(
    string Name, bool Connected, double? Volts, double? Amps, double? Watts,
    IReadOnlyList<PowerOutputStatus> Outputs, IReadOnlyList<DewHeater> DewHeaters, string? Locked);

/// <summary>
/// The power box's outputs and dew heaters, with what keeps a slip from cutting the power to the mount or the mini PC:
/// outputs marked always on, and no switching while a plan runs. Which are always on is in power-keep.json.
/// </summary>
public sealed class PowerBoxService
{
    private readonly EquipmentService _equipment;
    private readonly Func<bool> _planRunning;
    private readonly ActivityLog _log;
    private readonly string _file;
    private readonly object _sync = new();
    private readonly Dictionary<string, HashSet<string>> _keep; // by power box: the outputs' ids

    public PowerBoxService(EquipmentService equipment, Func<bool> planRunning, IOptions<NovaOptions> options, ActivityLog log)
    {
        _equipment = equipment;
        _planRunning = planRunning;
        _log = log;
        _file = Path.Combine(options.Value.ResolveConfigDirectory(), "power-keep.json");
        _keep = Load();
    }

    public PowerBoxStatus? Status
    {
        get
        {
            if (_equipment.PowerBox is not { } box) return null;
            if (!box.IsConnected) return new PowerBoxStatus(box.Name, false, null, null, null, [], [], null);
            return new PowerBoxStatus(box.Name, true, box.Volts, box.Amps, box.Watts,
                box.Outputs.Select(o => new PowerOutputStatus(o.Id, o.Name, o.On, o.Amps, IsKept(box.Name, o.Id))).ToList(),
                box.DewHeaters, Locked);
        }
    }

    private string? Locked => _planRunning() ? "Locked while the plan runs" : null;

    /// <exception cref="InvalidOperationException">It's locked, always on or not connected, or the power box refused.</exception>
    public async Task SetOutputAsync(string id, bool on)
    {
        var box = Connected();
        var output = Output(box, id);
        if (Locked is { } locked) throw new InvalidOperationException(locked);
        if (!on && IsKept(box.Name, id)) throw new InvalidOperationException($"{output.Name} is set to stay on: press Always on first to allow it");
        // Not cancelled if the page goes away: a command that's been sent has to be waited for.
        await box.SetOutputAsync(id, on, CancellationToken.None);
        _log.Info($"{box.Name}: {output.Name} switched {(on ? "on" : "off")}");
        _equipment.NotifyDevicesChanged();
    }

    public async Task SetDewAsync(string id, bool? on, double? level, bool? auto)
    {
        var box = Connected();
        var heater = box.DewHeaters.FirstOrDefault(h => h.Id == id) ?? throw new ArgumentException($"{box.Name} has no dew heater '{id}'");
        if (level is { } l && !(l is >= 0 and <= 100)) throw new ArgumentException("A dew heater's level must be between 0 and 100%");
        await box.SetDewAsync(id, on, level, auto, CancellationToken.None);
        var what = new[] { on is { } o ? o ? "on" : "off" : null, level is { } v ? $"{v:0}%" : null, auto is { } a ? a ? "automatic" : "by hand" : null };
        _log.Info($"{box.Name}: dew heater {heater.Name} {string.Join(", ", what.Where(w => w is not null))}");
        _equipment.NotifyDevicesChanged();
    }

    /// <summary>Marks an output as always on, or no longer.</summary>
    public void SetKeep(string id, bool keep)
    {
        var box = Connected();
        var output = Output(box, id);
        if (keep && !output.On) throw new InvalidOperationException($"{output.Name} is off: switch it on first");
        lock (_sync)
        {
            if (!_keep.TryGetValue(box.Name, out var kept)) _keep[box.Name] = kept = [];
            if (keep) kept.Add(id);
            else kept.Remove(id);
            Write();
        }
        _log.Info($"{box.Name}: {output.Name} {(keep ? "stays on" : "can be switched off")}");
        _equipment.NotifyDevicesChanged();
    }

    private IPowerBox Connected() =>
        _equipment.PowerBox is { IsConnected: true } box ? box : throw new InvalidOperationException("No power box connected");

    private static PowerOutput Output(IPowerBox box, string id) =>
        box.Outputs.FirstOrDefault(o => o.Id == id) ?? throw new ArgumentException($"{box.Name} has no output '{id}'");

    private bool IsKept(string box, string id)
    {
        lock (_sync) return _keep.TryGetValue(box, out var kept) && kept.Contains(id);
    }

    private Dictionary<string, HashSet<string>> Load()
    {
        try
        {
            if (File.Exists(_file)) return JsonSerializer.Deserialize<Dictionary<string, HashSet<string>>>(File.ReadAllText(_file)) ?? [];
        }
        catch (Exception ex)
        {
            _log.Warn($"Ignoring unreadable {_file}: {ex.Message}");
        }
        return [];
    }

    private void Write()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(_keep, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            _log.Error($"Could not save {_file}", ex);
        }
    }
}
