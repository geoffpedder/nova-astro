namespace Nova.Server.Services;

/// <summary>
/// DSLR and mirrorless cameras (Canon, Nikon, Sony, Fujifilm) aren't hot-pluggable in INDI: their driver (gphoto)
/// only looks for cameras when it starts, so one plugged in or switched on afterwards is never found, and one
/// unplugged and plugged back in is left with a dead link. This notices such a camera appearing or going on USB and
/// restarts its driver, so it finds it again; NOVA then connects it as it does any device that comes back. Linux only.
/// </summary>
public sealed class UsbCameraWatcher(DriverSetupService drivers, EquipmentService equipment, ActivityLog log) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(3);

    /// <summary>
    /// How long a camera is left after it appears before its driver looks for it: just plugged in or switched on, a
    /// camera answers "unknown model" for a few seconds.
    /// </summary>
    public TimeSpan Settle { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>The USB devices there now, as "bus-port vendor:product" (replaceable in tests).</summary>
    public Func<IReadOnlySet<string>> ListDevices { get; set; } = SystemDevices;

    /// <summary>Camera makers by USB vendor id, and the gphoto drivers that drive their cameras.</summary>
    public static readonly IReadOnlyDictionary<string, (string Maker, string[] Drivers)> Makers =
        new Dictionary<string, (string, string[])>(StringComparer.OrdinalIgnoreCase)
        {
            ["04a9"] = ("Canon", ["indi_canon_ccd", "indi_gphoto_ccd"]),
            ["04b0"] = ("Nikon", ["indi_nikon_ccd", "indi_gphoto_ccd"]),
            ["054c"] = ("Sony", ["indi_sony_ccd", "indi_gphoto_ccd"]),
            ["04cb"] = ("Fujifilm", ["indi_fuji_ccd", "indi_gphoto_ccd"]),
        };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!OperatingSystem.IsLinux() || !drivers.Applicable) return;
        var known = ListDevices();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(Every, stoppingToken);
                var now = ListDevices();
                var appeared = Cameras(now.Except(known));
                var gone = Cameras(known.Except(now));
                known = now;
                if (appeared.Count + gone.Count == 0) continue;
                if (appeared.Count > 0) await Task.Delay(Settle, stoppingToken);
                await RestartFor(appeared, "plugged in", stoppingToken);
                await RestartFor(gone, "unplugged", stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                log.Warn($"Couldn't restart a camera driver for a camera plugged in or out: {ex.Message}");
            }
        }
    }

    private async Task RestartFor(IReadOnlyList<string> makers, string what, CancellationToken ct)
    {
        if (makers.Count == 0) return;
        var selected = drivers.SelectedDrivers(out _);
        foreach (var driver in DriversFor(makers, selected))
        {
            if (Busy(driver))
            {
                log.Warn($"A {string.Join("/", makers)} camera was {what}, but {driver} is taking a frame: not restarting it");
                continue;
            }
            await drivers.RestartAsync(driver, $"A {string.Join("/", makers)} camera was {what}", ct);
        }
    }

    // Another camera on the same driver in the middle of a frame: restarting would lose it.
    private bool Busy(string driver) =>
        equipment.Provider.Drivers is { } control
        && equipment.Provider.Devices.Any(d => d.IsConnected && control.DriverOf(d.Name) == driver
            && equipment.Provider.GetCamera(d.Name)?.State is Nova.Core.Equipment.CameraState.Exposing or Nova.Core.Equipment.CameraState.Downloading);

    /// <summary>The makers (Canon, Nikon…) of the camera devices among these, from their vendor ids.</summary>
    public static IReadOnlyList<string> Cameras(IEnumerable<string> devices) =>
        devices.Select(d => d.Split(' ').LastOrDefault()?.Split(':')[0] ?? "")
            .Where(Makers.ContainsKey).Select(v => Makers[v].Maker).Distinct().Order().ToList();

    /// <summary>The chosen drivers that drive these makers' cameras.</summary>
    public static IReadOnlyList<string> DriversFor(IEnumerable<string> makers, IEnumerable<string> selected)
    {
        var wanted = makers.SelectMany(m => Makers.Values.Where(x => x.Maker == m).SelectMany(x => x.Drivers)).ToHashSet();
        return selected.Where(wanted.Contains).Distinct().ToList();
    }

    private static IReadOnlySet<string> SystemDevices()
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            foreach (var dir in Directory.EnumerateDirectories("/sys/bus/usb/devices"))
            {
                var vendor = Path.Combine(dir, "idVendor");
                if (!File.Exists(vendor)) continue; // an interface, not a device
                var product = Path.Combine(dir, "idProduct");
                found.Add($"{Path.GetFileName(dir)} {File.ReadAllText(vendor).Trim()}:{(File.Exists(product) ? File.ReadAllText(product).Trim() : "")}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
        return found;
    }
}
