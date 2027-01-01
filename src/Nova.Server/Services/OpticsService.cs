using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Nova.Core.Equipment;

namespace Nova.Server.Services;

/// <summary>A named optical configuration, e.g. "RedCat 51" or "RedCat 51 + 0.8× reducer".</summary>
public sealed record OpticsPreset(string Name, double FocalLength, double Aperture)
{
    public Optics ToOptics() => new(FocalLength, Aperture);
}

/// <summary>
/// A camera's chosen preset (one of the shared ones), its sensor as last seen (for framing while it's away) or as
/// typed in before it ever connected, and the gain and offset to set whenever it connects (null: leave the driver's own).
/// </summary>
public sealed record CameraOptics(
    string? Active, int? SensorWidth = null, int? SensorHeight = null, double? PixelSize = null,
    double? Gain = null, double? Offset = null);

/// <summary>optics.json: the presets, shared by every camera, and each camera's settings.</summary>
public sealed record OpticsFile(List<OpticsPreset> Presets, Dictionary<string, CameraOptics> Cameras);

/// <param name="ImageScale">Arcseconds per unbinned pixel with this camera, when both focal length and pixel size are known.</param>
/// <param name="UsedBy">The other cameras using this preset.</param>
public sealed record OpticsPresetInfo(string Name, double FocalLength, double Aperture, double FocalRatio, double? ImageScale,
    IReadOnlyList<string>? UsedBy = null);

/// <param name="ActivePreset">The preset sent to the driver; its values are repeated at the top level for convenience.</param>
/// <param name="Present">The driver lists this camera now (connected or not); otherwise it's only remembered.</param>
/// <param name="SensorFromCamera">Connected, and its driver reports its own pixel size (a DSLR's doesn't: NOVA's is used).</param>
public sealed record CameraOpticsInfo(
    string Camera, bool Connected, string? ActivePreset, double? FocalLength, double? Aperture,
    double? PixelSize, double? FocalRatio, double? ImageScale, IReadOnlyList<OpticsPresetInfo> Presets,
    int? SensorWidth = null, int? SensorHeight = null, double? DefaultGain = null, double? DefaultOffset = null,
    bool BuiltInDefaults = false, bool Present = false, bool SensorFromCamera = false);

/// <summary>
/// Remembers named optics presets, shared by every camera (two cameras on one telescope, or a camera swapped for
/// another, use the same one), and gives each camera's chosen preset to its driver every time it connects — whoever
/// connects it, NOVA or PHD2 — so FITS headers are complete and INDI stops warning "Telescope focal length is missing".
/// All of it can be set up with the camera away (indoors, before a night out); a camera never connected can be added
/// by name, with its sensor typed in, and what it reports when it connects replaces that.
/// </summary>
public sealed class OpticsService
{
    private readonly EquipmentService _equipment;
    private readonly ActivityLog _log;
    private readonly string _file;
    private readonly object _sync = new();
    private readonly List<OpticsPreset> _presets;
    private readonly Dictionary<string, CameraOptics> _cameras;
    // Cameras whose current connection has already received their optics.
    private readonly HashSet<string> _applied = new(StringComparer.Ordinal);

    /// <summary>Awaited before a camera gets its gain and offset: its other settings go first, as a read mode can change these.</summary>
    public Func<string, Task>? BeforeGain { get; set; }

    public OpticsService(EquipmentService equipment, IOptions<NovaOptions> options, ActivityLog log)
    {
        _equipment = equipment;
        _log = log;
        _file = Path.Combine(options.Value.ResolveConfigDirectory(), "optics.json");
        (_presets, _cameras) = Load();
        equipment.DevicesChanged += (_, _) => ApplyToNewConnections();
    }

    /// <summary>Every camera that's present or has saved presets.</summary>
    public IReadOnlyList<CameraOpticsInfo> All
    {
        get
        {
            var cameras = _equipment.VisibleDevices.Where(d => d.Kinds.Contains(DeviceKind.Camera)).ToList();
            RememberSensors(cameras.Where(c => c.IsConnected).Select(c => c.Name));
            Dictionary<string, CameraOptics> saved;
            List<OpticsPreset> library;
            lock (_sync) (saved, library) = (new(_cameras), [.. _presets]);

            var hidden = _equipment.Provider.Devices.Select(d => d.Name).Except(cameras.Select(c => c.Name)).ToHashSet();
            HashSet<string> dslrFilled;
            lock (_sync) dslrFilled = new(_filled);
            return cameras.Select(c => c.Name).Union(saved.Keys.Where(k => !hidden.Contains(k))).Order().Select(name =>
            {
                saved.TryGetValue(name, out var presets);
                var builtIn = presets?.Gain is null && presets?.Offset is null ? BuiltInDefaults(name) : null;
                // A camera that isn't connected may still list a pixel size (the simulator's), or a stale one: the
                // saved one (last seen, or typed in) is what counts until it connects.
                var live = cameras.Any(c => c.Name == name && c.IsConnected) ? _equipment.Provider.GetCamera(name)?.PixelSize : null;
                var pixel = live ?? presets?.PixelSize ?? _equipment.Provider.GetCamera(name)?.PixelSize;
                var active = library.FirstOrDefault(p => p.Name == presets?.Active);
                return new CameraOpticsInfo(
                    name,
                    cameras.Any(c => c.Name == name && c.IsConnected),
                    active?.Name,
                    active?.FocalLength,
                    active?.Aperture,
                    pixel,
                    active is null ? null : Math.Round(active.ToOptics().FocalRatio, 2),
                    active is not null && pixel is { } p ? Math.Round(active.ToOptics().ImageScale(p), 3) : null,
                    library.Select(x => new OpticsPresetInfo(x.Name, x.FocalLength, x.Aperture,
                        Math.Round(x.ToOptics().FocalRatio, 2),
                        pixel is { } px ? Math.Round(x.ToOptics().ImageScale(px), 3) : null,
                        saved.Where(c => c.Key != name && c.Value.Active == x.Name && !hidden.Contains(c.Key))
                            .Select(c => c.Key).Order().ToList())).ToList(),
                    presets?.SensorWidth,
                    presets?.SensorHeight,
                    presets?.Gain ?? builtIn?.Gain,
                    presets?.Offset ?? builtIn?.Offset,
                    builtIn is not null,
                    cameras.Any(c => c.Name == name),
                    live is not null && !dslrFilled.Contains(name) && _equipment.Provider.GetCamera(name)?.IsDslr != true);
            }).ToList();
        }
    }

    /// <summary>Notes connected cameras' sensor size and pixel size, so framing works with the camera away.</summary>
    private void RememberSensors(IEnumerable<string> connected)
    {
        var changed = false;
        foreach (var name in connected)
        {
            // A DSLR's driver learns the width and height from its first frame but never the pixel size: that stays
            // NOVA's (typed in), and nothing is remembered from a driver that knows neither.
            if (_equipment.Provider.GetCamera(name) is not { SensorSize: { } size } camera || camera.PixelSize is null) continue;
            lock (_sync)
            {
                var presets = _cameras.TryGetValue(name, out var existing) ? existing : new CameraOptics(null);
                if (presets.SensorWidth == size.Width && presets.SensorHeight == size.Height && presets.PixelSize == camera.PixelSize) continue;
                // Not what NOVA had for it (typed in before it ever connected, perhaps): say so, as framing changes.
                if (presets.SensorWidth is { } w && presets.SensorHeight is { } h && presets.PixelSize is { } p && camera.PixelSize is { } real
                    && (w != size.Width || h != size.Height || Math.Abs(p - real) > 0.005))
                    _log.Warn($"{name} reports a {size.Width} × {size.Height} sensor with {real:0.##} µm pixels, not the " +
                              $"{w} × {h} at {p:0.##} µm NOVA had for it: using the camera's");
                _cameras[name] = presets with { SensorWidth = size.Width, SensorHeight = size.Height, PixelSize = camera.PixelSize };
                changed = true;
            }
        }
        if (changed) Save();
    }

    /// <summary>
    /// Remembers a camera NOVA hasn't seen yet, by the name its driver gives it (e.g. "ZWO CCD ASI2600MC Pro"), so its
    /// optics, sensor and gain can be set up before it's ever plugged in.
    /// </summary>
    public void AddCamera(string camera)
    {
        var name = CheckName(camera);
        lock (_sync)
        {
            if (_cameras.ContainsKey(name)) throw new ArgumentException($"{name} is already in the list");
            _cameras[name] = new CameraOptics(null);
        }
        Save();
        _log.Info($"{name}: added, to set up before it connects");
    }

    /// <summary>Forgets a camera that isn't here: its preset choice, sensor and gain. The presets themselves stay.</summary>
    public void ForgetCamera(string camera)
    {
        if (_equipment.Provider.Devices.Any(d => d.Name == camera))
            throw new ArgumentException($"{camera} is here: only a camera that's away can be forgotten");
        lock (_sync)
            if (!_cameras.Remove(camera)) throw new ArgumentException($"There's no camera '{camera}'");
        Save();
        _log.Info($"{camera}: forgotten");
    }

    /// <summary>
    /// The sensor of a camera that isn't connected (width and height in pixels, pixel size in µm), for framing and the
    /// image scale. A connected camera's own replace it, and are what's used once it has connected.
    /// </summary>
    public void SetSensor(string camera, int width, int height, double pixelSize)
    {
        var name = CheckName(camera);
        if (width is < 16 or > 100_000 || height is < 16 or > 100_000) throw new ArgumentException("Width and height must be between 16 and 100000 pixels");
        if (pixelSize is < 0.5 or > 50) throw new ArgumentException("Pixel size must be between 0.5 and 50 µm");
        var connected = _equipment.Provider.Devices.Any(d => d.Name == name && d.IsConnected);
        bool filled;
        lock (_sync) filled = _filled.Contains(name);
        if (connected && !filled && _equipment.Provider.GetCamera(name) is { IsDslr: false, PixelSize: not null })
            throw new ArgumentException($"{name} is connected, and its sensor is what it reports");
        pixelSize = Math.Round(pixelSize, 2);
        lock (_sync)
        {
            var presets = _cameras.TryGetValue(name, out var existing) ? existing : new CameraOptics(null);
            _cameras[name] = presets with { SensorWidth = width, SensorHeight = height, PixelSize = pixelSize };
        }
        Save();
        _log.Info($"{name}: sensor {width} × {height}, {pixelSize:0.##} µm pixels (typed in)");
        // Connected but not knowing its sensor (a DSLR): it needs it before it will take a frame.
        if (connected) _ = FillSensorAsync(name, CancellationToken.None, replace: true);
    }

    /// <summary>
    /// Gives a connected camera whose driver doesn't know its sensor (DSLR drivers until their first frame, which they
    /// refuse to take without one) the sensor NOVA has for it. True when the driver has a pixel size afterwards.
    /// </summary>
    /// <summary>
    /// Before a frame, and when a camera connects: makes sure its driver has a sensor it uses. A DSLR's driver is
    /// given NOVA's once per connection even when it shows one, as it may show a pixel size it saved without using it.
    /// </summary>
    public Task<bool> EnsureSensorAsync(string camera, CancellationToken ct)
    {
        if (_equipment.Provider.GetCamera(camera) is not { IsConnected: true } device) return Task.FromResult(false);
        bool given;
        lock (_sync) given = _filled.Contains(camera);
        if (device.IsDslr && !given) return FillSensorAsync(camera, ct, replace: true);
        return device.PixelSize is null ? FillSensorAsync(camera, ct) : Task.FromResult(true);
    }

    /// <param name="replace">Give it NOVA's even though it has one (NOVA's own, given earlier, then changed).</param>
    public async Task<bool> FillSensorAsync(string camera, CancellationToken ct, bool replace = false)
    {
        if (_equipment.Provider.GetCamera(camera) is not { IsConnected: true } device) return false;
        if (device.PixelSize is not null && !replace) return true;
        CameraOptics? saved;
        lock (_sync) _cameras.TryGetValue(camera, out saved);
        if (saved is not { SensorWidth: { } w, SensorHeight: { } h, PixelSize: { } p })
        {
            _log.Warn($"{camera} doesn't know its sensor size, and won't take a frame until it does. Type it in under " +
                      "Sensor in the Camera panel (the camera's width and height in pixels, and its pixel size in µm).");
            return false;
        }
        try
        {
            await device.SetSensorAsync(w, h, p, ct);
            for (var i = 0; i < 20 && (device.PixelSize is not { } now || Math.Abs(now - p) > 0.005); i++) await Task.Delay(100, ct);
            if (device.PixelSize is null) return false;
            lock (_sync) _filled.Add(camera);
            _log.Info($"{camera} doesn't report its sensor until its first frame: gave it NOVA's ({w} × {h}, {p:0.##} µm pixels)");
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Warn($"Couldn't give {camera} its sensor size: {ex.Message}");
            return false;
        }
    }

    private static string CheckName(string camera)
    {
        var name = camera?.Trim() ?? "";
        if (name.Length == 0) throw new ArgumentException("Which camera?");
        if (name.Length > 100) throw new ArgumentException("Camera names can be at most 100 characters");
        return name;
    }

    /// <summary>
    /// Adds or updates a preset (renaming it if <paramref name="originalName"/> differs) and makes it this camera's.
    /// Changing one changes it for every camera using it.
    /// </summary>
    public async Task SavePresetAsync(string camera, OpticsPreset preset, string? originalName, CancellationToken ct)
    {
        var name = preset.Name.Trim();
        if (name.Length == 0) throw new ArgumentException("Give the preset a name");
        if (name.Length > 60) throw new ArgumentException("Preset names can be at most 60 characters");
        if (preset.FocalLength is <= 0 or > 20_000) throw new ArgumentException("Focal length must be between 1 and 20000 mm");
        if (preset.Aperture is <= 0 or > 3_000) throw new ArgumentException("Aperture must be between 1 and 3000 mm");
        preset = preset with { Name = name };

        List<string> users;
        lock (_sync)
        {
            // Without an original name it's a new one, so it can't quietly change another camera's.
            var index = originalName is null ? -1 : _presets.FindIndex(p => p.Name.Equals(originalName, StringComparison.OrdinalIgnoreCase));
            if (_presets.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
                               && (index < 0 || !p.Name.Equals(_presets[index].Name, StringComparison.OrdinalIgnoreCase))))
                throw new ArgumentException($"There's already a preset called '{name}'");

            var oldName = index >= 0 ? _presets[index].Name : null;
            if (index >= 0) _presets[index] = preset;
            else _presets.Add(preset);
            // Every camera using it follows a rename, and this one takes it.
            foreach (var (other, settings) in _cameras.ToList())
                if (oldName is not null && settings.Active == oldName) _cameras[other] = settings with { Active = name };
            _cameras[camera] = (_cameras.TryGetValue(camera, out var existing) ? existing : new CameraOptics(null)) with { Active = name };
            users = _cameras.Where(c => c.Value.Active == name).Select(c => c.Key).ToList();
            foreach (var user in users) _applied.Remove(user);
        }
        Save();
        _log.Info($"{camera}: optics '{name}' ({preset.FocalLength:0.#} mm, f/{preset.ToOptics().FocalRatio:0.0#})");
        foreach (var user in users) await ApplyIfConnectedAsync(user, preset.ToOptics(), ct);
    }

    public async Task SelectPresetAsync(string camera, string name, CancellationToken ct)
    {
        OpticsPreset preset;
        lock (_sync)
        {
            if (_presets.FirstOrDefault(p => p.Name == name) is not { } found)
                throw new ArgumentException($"There's no optics preset '{name}'");
            preset = found;
            _cameras[camera] = (_cameras.TryGetValue(camera, out var existing) ? existing : new CameraOptics(null)) with { Active = name };
            _applied.Remove(camera);
        }
        Save();
        _log.Info($"{camera}: using optics '{name}'");
        await ApplyIfConnectedAsync(camera, preset.ToOptics(), ct);
    }

    /// <summary>
    /// Deletes a preset, for every camera. If it was this camera's, the first remaining one takes its place; other
    /// cameras using it are left with none.
    /// </summary>
    public async Task DeletePresetAsync(string camera, string name, CancellationToken ct)
    {
        OpticsPreset? nowActive = null;
        lock (_sync)
        {
            if (_presets.RemoveAll(p => p.Name == name) == 0) throw new ArgumentException($"There's no optics preset '{name}'");
            foreach (var (other, settings) in _cameras.ToList())
                if (settings.Active == name)
                    _cameras[other] = settings with { Active = other == camera ? _presets.FirstOrDefault()?.Name : null };
            if (_cameras.TryGetValue(camera, out var mine)) nowActive = _presets.FirstOrDefault(p => p.Name == mine.Active);
            _applied.Remove(camera);
        }
        Save();
        _log.Info($"{camera}: deleted optics '{name}'");
        if (nowActive is not null) await ApplyIfConnectedAsync(camera, nowActive.ToOptics(), ct);
    }

    /// <summary>
    /// The gain and offset to set every time this camera connects (drivers otherwise start with their own, e.g. the
    /// INDI ASI driver's 200). Null clears both; they aren't applied now, only at the next connection.
    /// </summary>
    public void SetConnectDefaults(string camera, double? gain, double? offset)
    {
        if (gain is < 0 or > 10_000 || offset is < 0 or > 10_000) throw new ArgumentException("Gain and offset must be between 0 and 10000");
        lock (_sync)
        {
            var presets = _cameras.TryGetValue(camera, out var existing) ? existing : new CameraOptics(null);
            _cameras[camera] = presets with { Gain = gain, Offset = offset };
        }
        Save();
        _log.Info(gain is null && offset is null
            ? $"{camera}: no default gain and offset (the driver's own are used)"
            : $"{camera}: connects with gain {gain:0.#} and offset {offset:0.#}");
    }

    /// <summary>
    /// NOVA's own gain and offset for a ZWO imaging camera that has none chosen: 100 and 50 rather than the driver's
    /// 200. At 100 the newer ZWO sensors (ASI2600, ASI533, ASI2400…) switch to their low-noise mode, at about unity
    /// gain. Only the imaging camera: a ZWO guide camera is left to PHD2.
    /// </summary>
    private (double Gain, double Offset)? BuiltInDefaults(string camera) =>
        camera.StartsWith("ZWO CCD", StringComparison.OrdinalIgnoreCase) && camera == _equipment.Camera?.Name ? (100, 50) : null;

    private Task ApplyIfConnectedAsync(string camera, Optics optics, CancellationToken ct) =>
        _equipment.Provider.Devices.Any(d => d.Name == camera && d.IsConnected)
            ? ApplyAsync(camera, optics, null, ct)
            : Task.CompletedTask;

    private void ApplyToNewConnections()
    {
        var connected = _equipment.Provider.Devices
            .Where(d => d.IsConnected && d.Kinds.Contains(DeviceKind.Camera))
            .Select(d => d.Name)
            .ToHashSet(StringComparer.Ordinal);

        List<(string Camera, Optics? Optics, CameraSettingsUpdate? Settings)> due = [];
        lock (_sync)
        {
            _applied.RemoveWhere(name => !connected.Contains(name)); // disconnected: re-apply next time
            foreach (var name in connected)
            {
                _cameras.TryGetValue(name, out var presets);
                var settings = presets?.Gain is not null || presets?.Offset is not null
                    ? new CameraSettingsUpdate(Gain: presets.Gain, Offset: presets.Offset)
                    : BuiltInDefaults(name) is { } builtIn ? new CameraSettingsUpdate(Gain: builtIn.Gain, Offset: builtIn.Offset) : null;
                var active = _presets.FirstOrDefault(p => p.Name == presets?.Active);
                if ((active is not null || settings is not null) && _applied.Add(name))
                    due.Add((name, active?.ToOptics(), settings));
            }
        }

        foreach (var (camera, optics, settings) in due)
            _ = ApplyAsync(camera, optics, settings, CancellationToken.None);

        List<string> fresh;
        lock (_sync)
        {
            _sensorChecked.RemoveWhere(name => !connected.Contains(name));
            _filled.RemoveWhere(name => !connected.Contains(name));
            fresh = connected.Where(_sensorChecked.Add).ToList();
        }
        foreach (var camera in fresh) _ = FillSensorSoonAsync(camera);
    }

    // Cameras whose current connection has had its sensor checked, and those given NOVA's (so still editable).
    private readonly HashSet<string> _sensorChecked = new(StringComparer.Ordinal);
    private readonly HashSet<string> _filled = new(StringComparer.Ordinal);

    private async Task FillSensorSoonAsync(string camera)
    {
        // Drivers define CCD_INFO as they connect: give them a moment before deciding it has no pixel size.
        await Task.Delay(SensorCheckDelay);
        await EnsureSensorAsync(camera, CancellationToken.None);
    }

    /// <summary>How long after a camera connects its sensor is checked (shorter in tests).</summary>
    public TimeSpan SensorCheckDelay { get; init; } = TimeSpan.FromSeconds(3);

    private async Task ApplyAsync(string camera, Optics? optics, CameraSettingsUpdate? settings, CancellationToken ct)
    {
        if (_equipment.Provider.GetCamera(camera) is not { } device) return;
        try
        {
            if (optics is not null) await device.SetOpticsAsync(optics, ct);
            lock (_sync) _applied.Add(camera);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            lock (_sync) _applied.Remove(camera);
            _log.Warn($"Couldn't give {camera} its optics: {ex.Message}");
        }
        if (settings is null) return;
        try
        {
            if (BeforeGain is { } before) await before(camera);
            // Drivers define gain and offset just after connecting (ZWO's in CCD_CONTROLS): wait for them.
            for (var i = 0; i < 50 && device.IsConnected
                 && ((settings.Gain is not null && device.Controls.Gain is null) || (settings.Offset is not null && device.Controls.Offset is null)); i++)
                await Task.Delay(200, ct);
            var controls = device.Controls;
            settings = settings with { Gain = controls.Gain is null ? null : settings.Gain, Offset = controls.Offset is null ? null : settings.Offset };
            if (settings.Gain is null && settings.Offset is null) return;
            await device.ApplyAsync(settings, ct);
            _log.Info($"{camera}: gain {settings.Gain:0.#}, offset {settings.Offset:0.#} (its defaults)");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Warn($"Couldn't set {camera}'s default gain and offset: {ex.Message}");
        }
    }

    private (List<OpticsPreset>, Dictionary<string, CameraOptics>) Load()
    {
        try
        {
            if (!File.Exists(_file)) return ([], new());
            var root = JsonNode.Parse(File.ReadAllText(_file))?.AsObject();
            if (root?["Cameras"] is JsonObject && root["Presets"] is JsonArray)
            {
                var file = root.Deserialize<OpticsFile>();
                return ([.. file?.Presets ?? []], new(file?.Cameras ?? []));
            }
            return Migrate(root);
        }
        catch (Exception ex)
        {
            _log.Warn($"Ignoring unreadable {_file}: {ex.Message}");
            return ([], new());
        }
    }

    /// <summary>
    /// From when each camera had its own presets: pooled into one list. A name two cameras used for different
    /// optics gets the camera's name added, e.g. "Default (ZWO CCD ASI120MM Mini)".
    /// </summary>
    private static (List<OpticsPreset>, Dictionary<string, CameraOptics>) Migrate(JsonObject? root)
    {
        var owned = new List<(string Camera, OpticsPreset Preset, bool Active)>();
        var cameras = new Dictionary<string, CameraOptics>();
        foreach (var (camera, node) in root ?? [])
        {
            if (node is not JsonObject entry) continue;
            if (entry["Presets"] is { } list)
            {
                var settings = entry.Deserialize<CameraOptics>() ?? new(null);
                cameras[camera] = settings;
                owned.AddRange((list.Deserialize<List<OpticsPreset>>() ?? []).Select(p => (camera, p, p.Name == settings.Active)));
            }
            else if (entry.Deserialize<Optics>() is { FocalLength: > 0 } single)
            {
                // Before presets existed, one camera had one set of optics: keep it as "Default".
                cameras[camera] = new CameraOptics("Default");
                owned.Add((camera, new OpticsPreset("Default", single.FocalLength, single.Aperture), true));
            }
        }

        var shared = new List<OpticsPreset>();
        foreach (var group in owned.GroupBy(o => o.Preset.Name, StringComparer.OrdinalIgnoreCase))
        {
            var differ = group.Select(o => (o.Preset.FocalLength, o.Preset.Aperture)).Distinct().Count() > 1;
            foreach (var (camera, preset, active) in group)
            {
                var name = differ ? $"{preset.Name} ({camera})" : preset.Name;
                if (!shared.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) shared.Add(preset with { Name = name });
                if (active) cameras[camera] = cameras[camera] with { Active = name };
            }
        }
        return (shared, cameras);
    }

    // Readable when opened by hand: indented, and "+" or "×" in preset names left as they are.
    private static readonly JsonSerializerOptions FileFormat = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private void Save()
    {
        try
        {
            string json;
            lock (_sync) json = JsonSerializer.Serialize(new OpticsFile(_presets, _cameras), FileFormat);
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, json);
        }
        catch (Exception ex)
        {
            _log.Error($"Could not save optics to {_file}", ex);
        }
    }
}
