using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Nova.Core.Equipment;

namespace Nova.Server.Services;

/// <summary>A driver setting to put back whenever its camera connects.</summary>
/// <param name="Shown">The value as the driver settings show it, e.g. "1" or "TRAFFIC 30, SPEED 2".</param>
public sealed record RestoredSetting(string Property, string Label, string Shown, Dictionary<string, string> Values);

/// <param name="Applicable">Only cameras' settings can be restored.</param>
/// <param name="Saved">In the order they're put back.</param>
/// <param name="Allowed">The settings it has now that can be restored.</param>
public sealed record CameraRestoreInfo(bool Applicable, IReadOnlyList<RestoredSetting> Saved, IReadOnlyList<string> Allowed);

/// <summary>
/// The driver settings marked "Restore on connect" (a read mode, USB traffic…), for cameras that start with the
/// driver's own every time. Only those marked are kept, and they're sent, in the order they were marked, whenever the
/// camera connects, whoever connects it. Gain and offset have their own defaults (<see cref="OpticsService"/>), which
/// go after these, as a read mode can change them. Saved in camera-settings.json.
/// </summary>
public sealed class CameraRestoreService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // Not settings to put back: commands, what changes with every frame, the connection itself, and what NOVA sets.
    private static readonly HashSet<string> Never = new(StringComparer.OrdinalIgnoreCase)
    {
        "CONNECTION", "CONFIG_PROCESS", "SIMULATION", "ACTIVE_DEVICES", "SCOPE_INFO", "FITS_HEADER",
        "CCD_EXPOSURE", "CCD_ABORT_EXPOSURE", "CCD_FRAME", "CCD_FRAME_TYPE", "CCD_BINNING", "CCD_TEMPERATURE", "CCD_COOLER",
        "CCD_COOLER_POWER", "CCD_INFO", "CCD_GAIN", "CCD_OFFSET", "CCD_ISO", "CCD_CAPTURE_FORMAT", "CCD_CAPTURE_TARGET",
        "CCD_TRANSFER_FORMAT", "CCD_FAST_TOGGLE", "CCD_FAST_COUNT", "CCD_VIDEO_STREAM", "UPLOAD_MODE", "UPLOAD_SETTINGS",
    };
    private static readonly string[] NeverContaining = ["RESET", "ABORT", "ROTATOR", "ANGLE", "FOCUS"];
    private static readonly string[] NeverStarting = ["DEVICE_", "FILTER_", "TELESCOPE_", "GUIDER_", "RECORD_"];
    // ZWO's (and others') drivers have gain and offset among the rest in one property.
    private static readonly string[] NeverElements = ["Gain", "Offset"];

    private readonly EquipmentService _equipment;
    private readonly ActivityLog _log;
    private readonly string _file;
    private readonly object _sync = new();
    private readonly Dictionary<string, List<RestoredSetting>> _cameras;
    private readonly Dictionary<string, Task> _restoring = new(StringComparer.Ordinal); // by camera, this connection's

    /// <summary>How long to wait for the driver to offer a setting, and to take it (shorter in tests).</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(10);

    public CameraRestoreService(EquipmentService equipment, OpticsService optics, IOptions<NovaOptions> options, ActivityLog log)
    {
        _equipment = equipment;
        _log = log;
        _file = Path.Combine(options.Value.ResolveConfigDirectory(), "camera-settings.json");
        _cameras = Load();
        equipment.DevicesChanged += (_, _) => OnDevicesChanged();
        optics.BeforeGain = RestoredAsync;
    }

    public CameraRestoreInfo Info(string device)
    {
        if (!IsCamera(device)) return new CameraRestoreInfo(false, [], []);
        List<RestoredSetting> saved;
        lock (_sync) saved = [.. _cameras.GetValueOrDefault(device) ?? []];
        var allowed = _equipment.Provider.Settings?.GetProperties(device).Where(CanRestore).Select(p => p.Name).ToList();
        return new CameraRestoreInfo(true, saved, allowed ?? []);
    }

    /// <summary>Marks a setting to be restored with the value it has now, or no longer.</summary>
    /// <exception cref="ArgumentException">There's no such setting, or it isn't one to restore.</exception>
    public void Set(string device, string property, bool restore)
    {
        if (!restore)
        {
            lock (_sync)
            {
                if (_cameras.GetValueOrDefault(device) is not { } saved || saved.RemoveAll(s => s.Property == property) == 0) return;
                if (saved.Count == 0) _cameras.Remove(device);
                Save();
            }
            _log.Info($"{device}: {property} no longer restored on connect");
            return;
        }
        if (!IsCamera(device)) throw new ArgumentException("Only a camera's settings can be restored on connect");
        var p = Find(device, property) ?? throw new ArgumentException($"{device} has no property {property}");
        if (!CanRestore(p)) throw new ArgumentException($"{p.Label} can't be restored on connect");
        var setting = Describe(p, Kept(p).ToDictionary(e => e.Name, e => e.Value));
        Put(device, setting, add: true);
        _log.Info($"{device}: {p.Label} {setting.Shown} will be restored whenever it connects");
    }

    /// <summary>A setting was changed in the driver settings: if it's one to restore, the new value is.</summary>
    public void Changed(string device, string property, IReadOnlyDictionary<string, string> values)
    {
        RestoredSetting? saved;
        lock (_sync) saved = _cameras.GetValueOrDefault(device)?.FirstOrDefault(s => s.Property == property);
        if (saved is null || Find(device, property) is not { } p) return;
        var merged = new Dictionary<string, string>(saved.Values);
        // Choosing one of several switches the others off.
        if (p.Rule == "OneOfMany" && values.Any(v => IsOn(v.Value)))
            foreach (var name in merged.Keys.ToList()) merged[name] = "Off";
        foreach (var (name, value) in values)
            if (Kept(p).Any(e => e.Name == name)) merged[name] = p.Kind == DevicePropertyKind.Switch ? IsOn(value) ? "On" : "Off" : value;
        Put(device, Describe(p, merged), add: false);
    }

    /// <summary>Done when this connection of the camera has had its settings put back (at once when there are none).</summary>
    public Task RestoredAsync(string camera)
    {
        lock (_sync)
        {
            if (!_cameras.TryGetValue(camera, out var saved) || !IsConnected(camera)) return Task.CompletedTask;
            if (!_restoring.TryGetValue(camera, out var task))
            {
                RestoredSetting[] settings = [.. saved];
                _restoring[camera] = task = Task.Run(() => RestoreAsync(camera, settings));
            }
            return task;
        }
    }

    private void OnDevicesChanged()
    {
        var connected = _equipment.Provider.Devices.Where(d => d.IsConnected && d.Kinds.Contains(DeviceKind.Camera)).Select(d => d.Name).ToList();
        lock (_sync)
        {
            foreach (var gone in _restoring.Keys.Except(connected).ToList()) _restoring.Remove(gone);
            // Connected with nothing to restore: marking a setting later doesn't set this connection off.
            foreach (var camera in connected.Where(c => !_cameras.ContainsKey(c))) _restoring.TryAdd(camera, Task.CompletedTask);
        }
        foreach (var camera in connected) _ = RestoredAsync(camera);
    }

    private async Task RestoreAsync(string camera, IReadOnlyList<RestoredSetting> settings)
    {
        List<string> done = [];
        foreach (var setting in settings)
        {
            try
            {
                // Drivers offer most settings just after connecting, and some only once another is set.
                if (!await UntilAsync(camera, () => Find(camera, setting.Property) is not null))
                {
                    if (!IsConnected(camera)) return;
                    _log.Warn($"{camera}: couldn't restore {setting.Label}, as its driver doesn't offer it now");
                    continue;
                }
                var p = Find(camera, setting.Property)!;
                if (!CanRestore(p)) continue; // its driver has changed: it's another kind of thing now
                var values = setting.Values.Where(v => Kept(p).Any(e => e.Name == v.Key)).ToDictionary();
                if (values.Count == 0 || Matches(p, values)) continue;
                // Of several choices only the one that's on is sent, as when it's pressed.
                var sent = p.Rule == "OneOfMany" ? values.Where(v => IsOn(v.Value)).ToDictionary() : values;
                if (sent.Count == 0) continue;
                await _equipment.Provider.Settings!.SetPropertyAsync(camera, setting.Property, sent, CancellationToken.None);
                if (await UntilAsync(camera, () => Find(camera, setting.Property) is { } now && Matches(now, values)))
                    done.Add($"{setting.Label} {setting.Shown}");
                else if (IsConnected(camera))
                    _log.Warn($"{camera}: {setting.Label} {setting.Shown} wasn't taken; it's {Shown(Find(camera, setting.Property))}");
            }
            catch (Exception ex)
            {
                _log.Warn($"{camera}: couldn't restore {setting.Label}: {ex.Message}");
            }
        }
        if (done.Count > 0) _log.Info($"{camera}: restored {string.Join(", ", done)}");
    }

    private async Task<bool> UntilAsync(string camera, Func<bool> condition)
    {
        var until = DateTime.UtcNow + Patience;
        while (!condition())
        {
            if (DateTime.UtcNow > until || !IsConnected(camera)) return false;
            await Task.Delay(100);
        }
        return true;
    }

    private bool IsCamera(string device) => _equipment.Provider.Devices.Any(d => d.Name == device && d.Kinds.Contains(DeviceKind.Camera));
    private bool IsConnected(string device) => _equipment.Provider.Devices.Any(d => d.Name == device && d.IsConnected);

    private DeviceProperty? Find(string device, string property) =>
        _equipment.Provider.Settings?.GetProperties(device).FirstOrDefault(p => p.Name == property);

    public static bool CanRestore(DeviceProperty p) =>
        p.Permission == "rw"
        && p.Kind is DevicePropertyKind.Number or DevicePropertyKind.Switch or DevicePropertyKind.Text
        // At most one on is how drivers make buttons.
        && (p.Kind != DevicePropertyKind.Switch || p.Rule is "OneOfMany" or "AnyOfMany")
        && !Never.Contains(p.Name)
        && !NeverStarting.Any(s => p.Name.StartsWith(s, StringComparison.OrdinalIgnoreCase))
        && !NeverContaining.Any(s => p.Name.Contains(s, StringComparison.OrdinalIgnoreCase))
        && Kept(p).Any();

    private static IEnumerable<DevicePropertyElement> Kept(DeviceProperty p) =>
        p.Elements.Where(e => !NeverElements.Contains(e.Name, StringComparer.OrdinalIgnoreCase));

    /// <summary>Drivers send numbers like 30.000000 or 0.10000000000000000555.</summary>
    private static string Tidy(string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n.ToString("0.######", CultureInfo.InvariantCulture) : value;

    private static bool IsOn(string value) => value.Trim().ToLowerInvariant() is "on" or "true" or "1";

    private static bool Matches(DeviceProperty p, IReadOnlyDictionary<string, string> values) =>
        values.All(v => p.Elements.FirstOrDefault(e => e.Name == v.Key) is { } e && p.Kind switch
        {
            DevicePropertyKind.Switch => IsOn(e.Value) == IsOn(v.Value),
            DevicePropertyKind.Number when double.TryParse(e.Value, CultureInfo.InvariantCulture, out var now)
                                           && double.TryParse(v.Value, CultureInfo.InvariantCulture, out var wanted) =>
                Math.Abs(now - wanted) <= Math.Max(1e-6, Math.Abs(wanted) * 1e-5),
            _ => e.Value.Trim() == v.Value.Trim(),
        });

    private static RestoredSetting Describe(DeviceProperty p, Dictionary<string, string> values) =>
        new(p.Name, p.Label, Shown(p, values), values);

    private static string Shown(DeviceProperty? p, IReadOnlyDictionary<string, string>? values = null)
    {
        if (p is null) return "gone";
        var elements = Kept(p).Select(e => (e.Label, Value: Tidy((values is null ? e.Value : values.GetValueOrDefault(e.Name, e.Value)).Trim()))).ToList();
        if (p.Kind == DevicePropertyKind.Switch)
            return elements.Where(e => IsOn(e.Value)).Select(e => e.Label).ToList() is { Count: > 0 } on ? string.Join(", ", on) : "off";
        return elements.Count == 1 ? elements[0].Value : string.Join(", ", elements.Select(e => $"{e.Label} {e.Value}"));
    }

    private void Put(string device, RestoredSetting setting, bool add)
    {
        lock (_sync)
        {
            if (!_cameras.TryGetValue(device, out var saved))
            {
                if (!add) return;
                _cameras[device] = saved = [];
            }
            var i = saved.FindIndex(s => s.Property == setting.Property);
            if (i >= 0) saved[i] = setting;
            else if (add) saved.Add(setting);
            Save();
        }
    }

    private Dictionary<string, List<RestoredSetting>> Load()
    {
        try
        {
            if (File.Exists(_file) && JsonSerializer.Deserialize<Dictionary<string, List<RestoredSetting>>>(File.ReadAllText(_file), Json) is { } saved)
                return new(saved, StringComparer.Ordinal);
        }
        catch (Exception ex)
        {
            _log.Warn($"Ignoring unreadable {_file}: {ex.Message}");
        }
        return new(StringComparer.Ordinal);
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(_cameras, Json));
        }
        catch (Exception ex)
        {
            _log.Warn($"Could not save {_file}: {ex.Message}");
        }
    }
}
