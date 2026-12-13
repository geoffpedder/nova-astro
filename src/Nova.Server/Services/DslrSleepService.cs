using System.Text.Json;
using Microsoft.Extensions.Options;
using Nova.Core.Equipment;

namespace Nova.Server.Services;

/// <summary>
/// Keeps a connected DSLR or mirrorless camera awake: their own auto power off (30 s on a Canon EOS R8) puts them to
/// sleep between frames, and a sleeping camera fails its next exposure. When one connects, its auto power off is
/// turned off; Disconnect equipment puts back what it had. The setting lives in the camera, so what it had is kept in
/// dslr-sleep.json until it's put back (a camera unplugged without disconnecting stays awake until the next time).
/// Only Canon's EOS cameras offer that setting through the driver, and even "off" doesn't stop an EOS R8 sleeping
/// after a few minutes, so every DSLR is also nudged: while it's idle, NOVA sends it the ISO it already has every
/// 15 seconds, which counts as using it.
/// </summary>
public sealed class DslrSleepService
{
    private readonly EquipmentService _equipment;
    private readonly ActivityLog _log;
    private readonly string _file;
    private readonly object _sync = new();
    private readonly Dictionary<string, string> _original;
    // Cameras whose current connection has been kept awake.
    private readonly HashSet<string> _done = new(StringComparer.Ordinal);

    /// <summary>How often an idle camera that can't turn its auto power off off is nudged.</summary>
    public TimeSpan NudgeEvery { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>How long after a camera connects its setting is changed (the driver defines it as it connects).</summary>
    public TimeSpan ConnectDelay { get; init; } = TimeSpan.FromSeconds(3);

    public DslrSleepService(EquipmentService equipment, IOptions<NovaOptions> options, ActivityLog log)
    {
        _equipment = equipment;
        _log = log;
        _file = Path.Combine(options.Value.ResolveConfigDirectory(), "dslr-sleep.json");
        _original = Load();
        equipment.DevicesChanged += (_, _) => OnDevicesChanged();
        equipment.Disconnecting += RestoreAsync;
    }

    private void OnDevicesChanged()
    {
        var connected = _equipment.Provider.Devices
            .Where(d => d.IsConnected && d.Kinds.Contains(DeviceKind.Camera)).Select(d => d.Name).ToHashSet(StringComparer.Ordinal);
        List<string> fresh;
        lock (_sync)
        {
            _done.RemoveWhere(name => !connected.Contains(name));
            fresh = connected.Where(_done.Add).ToList();
        }
        foreach (var camera in fresh) _ = KeepAwakeAsync(camera);
    }

    private async Task KeepAwakeAsync(string camera)
    {
        await Task.Delay(ConnectDelay);
        if (_equipment.Provider.GetCamera(camera) is not { IsConnected: true, IsDslr: true } device) return;
        // On M, INDI's DSLR driver takes exposures under 1 s at the camera's shutter speed, which fails on some
        // cameras (a Canon EOS R8); on B it uses bulb for everything, which works.
        try
        {
            if (await device.PreferRawAsync(CancellationToken.None) is { } was)
                _log.Info($"{camera}: set its capture format to RAW (it was on {was})");
        }
        catch (Exception ex)
        {
            _log.Warn($"Couldn't set {camera} to RAW: {ex.Message}");
        }
        if (device.ShootingMode is { } mode && !mode.Equals("Bulb", StringComparison.OrdinalIgnoreCase))
            _log.Info($"{camera} is on {mode}: for exposures shorter than 1 s, set its mode dial to B (bulb)");
        // Every DSLR is nudged: even "0" (off) only stretched a Canon EOS R8's sleep from 30 s to about 6 minutes,
        // while sending it its ISO every 15 s kept it awake with auto power off at 60 s.
        {
            bool first;
            lock (_sync) first = _nudging.Add(camera);
            if (first) _ = NudgeAsync(device);
        }
        try
        {
            var had = await device.PreventSleepAsync(CancellationToken.None);
            if (had is null) return; // no such setting, or already off
            lock (_sync)
            {
                if (_original.ContainsKey(camera)) return; // what it had before NOVA first changed it
                _original[camera] = had;
            }
            Save();
            _log.Info($"{camera}: its auto power off is off while NOVA uses it (it was {had} s), so it doesn't sleep between frames");
        }
        catch (Exception ex)
        {
            _log.Warn($"Couldn't stop {camera} from sleeping: {ex.Message}");
        }
    }

    // Cameras being nudged (one loop each, however often they reconnect).
    private readonly HashSet<string> _nudging = new(StringComparer.Ordinal);

    // Every so often while it's connected and idle, as long as this connection lasts.
    private async Task NudgeAsync(ICamera camera)
    {
        try
        {
            await NudgeWhileConnectedAsync(camera);
        }
        finally
        {
            lock (_sync) _nudging.Remove(camera.Name);
        }
    }

    private async Task NudgeWhileConnectedAsync(ICamera camera)
    {
        _log.Info($"{camera.Name}: NOVA keeps it busy while it's idle, so it doesn't fall asleep");
        var failures = 0;
        while (true)
        {
            await Task.Delay(NudgeEvery);
            lock (_sync)
                if (!_done.Contains(camera.Name)) return; // disconnected
            if (!camera.IsConnected) return;
            if (camera.State is not CameraState.Idle) continue;
            try
            {
                await camera.KeepAliveAsync(CancellationToken.None);
                failures = 0;
            }
            catch (Exception ex)
            {
                if (++failures == 3) _log.Warn($"Couldn't keep {camera.Name} awake: {ex.Message}");
            }
        }
    }

    private async Task RestoreAsync(IDevice device, CancellationToken ct)
    {
        string? had;
        lock (_sync) _original.TryGetValue(device.Name, out had);
        if (had is null || _equipment.Provider.GetCamera(device.Name) is not { } camera) return;
        await camera.AllowSleepAsync(had, ct);
        lock (_sync) _original.Remove(device.Name);
        Save();
        _log.Info($"{device.Name}: auto power off put back to {had} s");
    }

    private Dictionary<string, string> Load()
    {
        try
        {
            if (File.Exists(_file)) return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_file)) ?? [];
        }
        catch (Exception ex)
        {
            _log.Warn($"Ignoring unreadable {_file}: {ex.Message}");
        }
        return [];
    }

    private void Save()
    {
        try
        {
            string json;
            lock (_sync) json = JsonSerializer.Serialize(_original, new JsonSerializerOptions { WriteIndented = true });
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, json);
        }
        catch (Exception ex)
        {
            _log.Error($"Could not save {_file}", ex);
        }
    }
}
