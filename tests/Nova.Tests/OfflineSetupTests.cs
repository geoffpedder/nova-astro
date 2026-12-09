using Microsoft.Extensions.Logging.Abstractions;
using Nova.Server.Services;
using Opts = Microsoft.Extensions.Options.Options;

namespace Nova.Tests;

/// <summary>Setting up the optical train with the equipment away: cameras, sensors, gain, filter names.</summary>
public class OfflineSetupTests : IDisposable
{
    private const string Camera = "Simulated Camera";
    private const string Wheel = "Simulated Filter Wheel";
    private readonly string _config = Path.Combine(Path.GetTempPath(), "nova-tests-" + Guid.NewGuid().ToString("N"));
    private DateTime _now = new(2026, 12, 9, 20, 0, 0, DateTimeKind.Utc);

    public void Dispose()
    {
        if (Directory.Exists(_config)) Directory.Delete(_config, recursive: true);
    }

    private (EquipmentService Equipment, OpticsService Optics, FocusOffsetService Offsets, FilterNameService Names) Create()
    {
        var options = Opts.Create(new NovaOptions { Backend = "Simulator", ConfigDirectory = _config });
        var hub = new NullHubContext();
        var log = new ActivityLog(hub, NullLogger<ActivityLog>.Instance);
        var equipment = new EquipmentService(options, log);
        var optics = new OpticsService(equipment, options, log);
        var imaging = new ImagingService(equipment, optics, log, hub, options);
        var offsets = new FocusOffsetService(equipment, new AutofocusService(equipment, imaging, log, options), options, log);
        var names = new FilterNameService(equipment, offsets, options, log) { Clock = () => _now };
        return (equipment, optics, offsets, names);
    }

    [Fact]
    public async Task ACameraNeverConnectedCanBeAddedWithItsSensorOpticsAndGain()
    {
        var (_, optics, _, _) = Create();
        const string asi = "ZWO CCD ASI2600MC Pro";
        optics.AddCamera($"  {asi} ");
        Assert.Throws<ArgumentException>(() => optics.AddCamera(asi));
        optics.SetSensor(asi, 6248, 4176, 3.76);
        await optics.SavePresetAsync(asi, new OpticsPreset("Esprit 100", 550, 100), null, CancellationToken.None);
        optics.SetConnectDefaults(asi, 100, 50);

        var info = Create().Optics.All.Single(c => c.Camera == asi); // and kept over a restart
        Assert.False(info.Present);
        Assert.False(info.Connected);
        Assert.Equal((6248, 4176, 3.76), (info.SensorWidth!.Value, info.SensorHeight!.Value, info.PixelSize!.Value));
        Assert.Equal(1.41, info.ImageScale!.Value, 2);
        Assert.Equal((100.0, 50.0), (info.DefaultGain!.Value, info.DefaultOffset!.Value));

        Assert.Throws<ArgumentException>(() => optics.SetSensor(asi, 6248, 4176, 0));
        Assert.Throws<ArgumentException>(() => optics.SetSensor(asi, 1, 4176, 3.76));

        optics.ForgetCamera(asi);
        Assert.DoesNotContain(optics.All, c => c.Camera == asi);
        Assert.Contains(optics.All[0].Presets, p => p.Name == "Esprit 100"); // the preset stays for others
        Assert.Throws<ArgumentException>(() => optics.ForgetCamera(Camera)); // it's here
    }

    [Fact]
    public async Task ATypedInSensorIsReplacedByTheCamerasOwnWhenItConnects()
    {
        var (equipment, optics, _, _) = Create();
        optics.SetSensor(Camera, 4000, 3000, 2.9);
        var info = optics.All.Single(c => c.Camera == Camera);
        Assert.Equal((4000, 2.9), (info.SensorWidth!.Value, info.PixelSize!.Value));

        await equipment.ConnectAsync(CancellationToken.None);
        info = optics.All.Single(c => c.Camera == Camera);
        var camera = equipment.Camera!;
        Assert.Equal(camera.SensorSize!.Value.Width, info.SensorWidth);
        Assert.Equal(camera.PixelSize, info.PixelSize);
        // Connected, the camera's own sensor is the one: it can't be typed over.
        Assert.Throws<ArgumentException>(() => optics.SetSensor(Camera, 4000, 3000, 2.9));
        await equipment.DisconnectAsync(CancellationToken.None);
    }

    [Fact]
    public async Task FilterNamesSetWithTheWheelAwayAreGivenToItWhenItConnects()
    {
        var (equipment, _, offsets, names) = Create();
        await names.SetNamesAsync(Wheel, ["Lum", "Red", "Green", "Blue", "Hα"], CancellationToken.None);
        Assert.Equal(["Lum", "Red", "Green", "Blue", "Hα"], names.All.Single(w => w.Wheel == Wheel).Names);

        await equipment.ConnectAsync(CancellationToken.None);
        var wheel = equipment.FilterWheel!;
        _ = names.All; // seen connected
        Assert.Equal("L", wheel.Names[0]); // the driver's own for a moment, while it settles…
        Assert.Equal("Lum", names.All.Single(w => w.Wheel == Wheel).Names[0]); // …but NOVA shows its own
        _now += TimeSpan.FromSeconds(4);
        _ = names.All;
        for (var i = 0; i < 50 && wheel.Names[0] != "Lum"; i++) await Task.Delay(20);
        Assert.Equal(["Lum", "Red", "Green", "Blue", "Hα"], wheel.Names);
        await equipment.DisconnectAsync(CancellationToken.None);
    }

    [Fact]
    public async Task WithNoNamesSavedTheDriversAreTakenAndItsRenamesFollowed()
    {
        var (equipment, _, offsets, names) = Create();
        offsets.Save("Simulated Focuser", true, "L", new Dictionary<string, int> { ["L"] = 0, ["Ha"] = 90 });
        await equipment.ConnectAsync(CancellationToken.None);
        var wheel = equipment.FilterWheel!;
        _ = names.All;
        _now += TimeSpan.FromSeconds(4);
        Assert.Equal(["L", "R", "G", "B", "Ha"], names.All.Single(w => w.Wheel == Wheel).Names);

        // Renamed in the driver's own settings: NOVA follows, and so do the focus offsets.
        await wheel.SetNamesAsync(["L", "R", "G", "B", "H-alpha"], CancellationToken.None);
        _now += TimeSpan.FromSeconds(6);
        Assert.Equal("H-alpha", names.All.Single(w => w.Wheel == Wheel).Names[4]);
        Assert.Equal(90, offsets.For("Simulated Focuser")!.Offsets["H-alpha"]);
        Assert.False(offsets.For("Simulated Focuser")!.Offsets.ContainsKey("Ha"));

        // Renamed in NOVA while connected: straight to the wheel. Swapping two names swaps their offsets.
        await names.SetNamesAsync(Wheel, ["H-alpha", "R", "G", "B", "L"], CancellationToken.None);
        Assert.Equal("H-alpha", wheel.Names[0]);
        var moved = offsets.For("Simulated Focuser")!;
        Assert.Equal((90, 0), (moved.Offsets["L"], moved.Offsets["H-alpha"]));
        Assert.Equal("H-alpha", moved.Reference);

        // Connected, the wheel's slot count is fixed.
        await Assert.ThrowsAsync<ArgumentException>(() => names.SetNamesAsync(Wheel, ["L", "R"], CancellationToken.None));
        await equipment.DisconnectAsync(CancellationToken.None);
    }

    [Fact]
    public async Task FilterNamesMustBeThereAndDifferent()
    {
        var (_, _, _, names) = Create();
        await Assert.ThrowsAsync<ArgumentException>(() => names.SetNamesAsync(Wheel, ["L", "l"], CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => names.SetNamesAsync(Wheel, ["L", " "], CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => names.SetNamesAsync(Wheel, [], CancellationToken.None));

        // Away, any number of slots, and a wheel that's never been seen can be remembered and forgotten.
        await names.SetNamesAsync("ZWO EFW", ["L", "R", "G", "B", "Ha", "OIII", "SII"], CancellationToken.None);
        Assert.Equal(7, names.All.Single(w => w.Wheel == "ZWO EFW").Names.Count);
        Assert.False(names.All.Single(w => w.Wheel == "ZWO EFW").Present);
        names.Forget("ZWO EFW");
        Assert.DoesNotContain(names.All, w => w.Wheel == "ZWO EFW");
    }
}
