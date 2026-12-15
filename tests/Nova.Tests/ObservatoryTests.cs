using Microsoft.Extensions.Logging.Abstractions;
using Nova.Core.Equipment;
using Nova.Core.Simulation;
using Nova.Server.Services;
using Opts = Microsoft.Extensions.Options.Options;

namespace Nova.Tests;

/// <summary>The roof and weather station: the roof never closes on an unparked mount, and sequences open and close up.</summary>
public class ObservatoryTests : IDisposable
{
    private readonly string _config = Path.Combine(Path.GetTempPath(), "nova-tests-" + Guid.NewGuid().ToString("N"));

    public ObservatoryTests()
    {
        SimulatedRoof.TravelTime = TimeSpan.FromMilliseconds(300);
        SequencerService.WeatherPoll = TimeSpan.FromMilliseconds(100);
    }

    public void Dispose()
    {
        if (Directory.Exists(_config)) Directory.Delete(_config, recursive: true);
    }

    private sealed record Rig(EquipmentService Equipment, SequencerService Sequencer, ObservatoryService Observatory, ActivityLog Log, string Images)
    {
        public IRoof Roof => Equipment.Roof!;
        public IMount Mount => Equipment.Mount!;
        public ISimulatedWeather Weather => (ISimulatedWeather)Equipment.Weather!;
    }

    private async Task<Rig> SetUpAsync()
    {
        var images = Path.Combine(_config, "images");
        var options = Opts.Create(new NovaOptions
        {
            Backend = "Simulator", ConfigDirectory = _config, ImageDirectory = images, SolveExposureSeconds = 0,
            Phd2Host = "127.0.0.1", Phd2Port = 0, Phd2AutoConnect = false,
        });
        var hub = new NullHubContext();
        var log = new ActivityLog(hub, NullLogger<ActivityLog>.Instance);
        var equipment = new EquipmentService(options, log);
        var optics = new OpticsService(equipment, options, log);
        var imaging = new ImagingService(equipment, optics, log, hub, options);
        var solver = new PlateSolveService(equipment, imaging, optics, log, options) { UseRotator = false };
        var autofocus = new AutofocusService(equipment, imaging, log, options);
        var guider = new GuiderService(options, log);
        var observatory = new ObservatoryService(equipment, log);
        var sequencer = new SequencerService(equipment, imaging, solver, autofocus, guider, new SiteService(equipment, options, log), log, options)
        {
            Observatory = observatory,
        };
        await equipment.ConnectAsync(CancellationToken.None);
        return new Rig(equipment, sequencer, observatory, log, images);
    }

    /// <summary>Parked under a closed roof, as an observatory is left in the day.</summary>
    private static async Task CloseForTheDayAsync(Rig rig)
    {
        if (rig.Mount.State != MountState.Parked) await rig.Mount.ParkAsync(CancellationToken.None);
        await rig.Observatory.CloseRoofAsync(CancellationToken.None);
        Assert.Equal(RoofState.Closed, rig.Roof.State);
    }

    private static Sequence Plan(int frames, double seconds = 0.2) => new(
        "Test", new SequenceTarget("M 42", "05:35:17", "-05:23:28"),
        new SequenceStart(CoolCamera: false, CenterTarget: false, Autofocus: false, StartGuiding: false),
        [new SequenceRow(null, seconds, frames)], SequenceOrder.ByRow, new SequenceDither(EveryFrames: 0),
        new SequenceAutofocus(TemperatureChange: null, HfrIncreasePercent: null),
        new SequenceEnd(StopAt: SequenceEnd.Never), Weather: new SequenceWeather(ResumeAfterMinutes: 0));

    private static async Task WaitFor(Func<bool> condition, string what, int seconds = 30)
    {
        for (var i = 0; i < seconds * 20 && !condition(); i++) await Task.Delay(50);
        Assert.True(condition(), $"timed out waiting for {what}");
    }

    private static async Task<SequencerStatus> WaitForEnd(SequencerService sequencer, int seconds = 60)
    {
        await WaitFor(() => !sequencer.Running, "the sequence to finish", seconds);
        return sequencer.Status!;
    }

    [Fact]
    public async Task TheRoofNeverClosesOnAnUnparkedMountAndTheMountWaitsForTheRoof()
    {
        var rig = await SetUpAsync();
        await rig.Mount.UnparkAsync(CancellationToken.None);

        Assert.NotNull(rig.Observatory.CloseBlocked());
        await Assert.ThrowsAsync<InvalidOperationException>(() => rig.Observatory.CloseRoofAsync(CancellationToken.None));
        Assert.Equal(RoofState.Open, rig.Roof.State);

        await CloseForTheDayAsync(rig);
        Assert.Null(rig.Observatory.CloseBlocked());
        Assert.Contains("open it before unparking", rig.Observatory.UnparkBlocked());

        await rig.Observatory.OpenRoofAsync(CancellationToken.None);
        Assert.Null(rig.Observatory.UnparkBlocked());
    }

    [Fact]
    public async Task ASequenceOpensTheRoofUnparksAndClosesUpAtTheEnd()
    {
        var rig = await SetUpAsync();
        await CloseForTheDayAsync(rig);

        Assert.True(rig.Sequencer.Start(Plan(2), out var error), error);
        var end = await WaitForEnd(rig.Sequencer);

        Assert.Equal("Done", end.State);
        Assert.Equal(2, end.FramesDone);
        Assert.Equal(MountState.Parked, rig.Mount.State);
        Assert.Equal(RoofState.Closed, rig.Roof.State);
        Assert.Contains(rig.Log.Recent, e => e.Message == "Simulated Roof is open");
    }

    [Fact]
    public async Task WithOpeningTheRoofOffAClosedRoofStopsTheSequence()
    {
        var rig = await SetUpAsync();
        await CloseForTheDayAsync(rig);

        var plan = Plan(1) with { Start = Plan(1).Start with { OpenRoof = false } };
        Assert.True(rig.Sequencer.Start(plan, out var error), error);
        var end = await WaitForEnd(rig.Sequencer);

        Assert.Equal("Failed", end.State);
        Assert.Contains("opening it is off", end.Message);
        Assert.Equal(RoofState.Closed, rig.Roof.State);
        Assert.Equal(0, end.FramesDone);
    }

    [Fact]
    public async Task WaitsForSafeWeatherBeforeOpening()
    {
        var rig = await SetUpAsync();
        await CloseForTheDayAsync(rig);
        rig.Weather.Safety = WeatherSafety.Unsafe;

        Assert.True(rig.Sequencer.Start(Plan(1), out var error), error);
        await WaitFor(() => rig.Sequencer.Status?.Step == "Weather", "it to wait for the weather");
        await Task.Delay(500);
        Assert.Equal(RoofState.Closed, rig.Roof.State);
        Assert.Equal(MountState.Parked, rig.Mount.State);

        rig.Weather.Safety = WeatherSafety.Safe;
        var end = await WaitForEnd(rig.Sequencer);
        Assert.Equal("Done", end.State);
        Assert.Equal(1, end.FramesDone);
    }

    [Fact]
    public async Task UnsafeWeatherStopsTheFrameClosesUpAndOpensAgainWhenSafe()
    {
        var rig = await SetUpAsync();
        await CloseForTheDayAsync(rig);

        // Long frames, so the weather turns in the middle of one.
        Assert.True(rig.Sequencer.Start(Plan(3, seconds: 3), out var error), error);
        await WaitFor(() => rig.Sequencer.Status?.Step == "Exposing" && rig.Roof.State == RoofState.Open, "the first frame");
        await Task.Delay(500);

        rig.Weather.Safety = WeatherSafety.Unsafe;
        rig.Observatory.Check(); // as its timer would, a moment later
        await WaitFor(() => rig.Roof.State == RoofState.Closed, "the roof to close for the weather");
        Assert.Equal(MountState.Parked, rig.Mount.State);
        Assert.Contains(rig.Log.Recent, e => e.Message.Contains("Frame abandoned"));
        Assert.Equal(0, rig.Sequencer.Status!.FramesDone);

        rig.Weather.Safety = WeatherSafety.Safe;
        rig.Observatory.Check();
        var end = await WaitForEnd(rig.Sequencer);

        Assert.Equal("Done", end.State);
        Assert.Equal(3, end.FramesDone);
        Assert.Equal(RoofState.Closed, rig.Roof.State); // closed again at the end
        Assert.Contains(rig.Log.Recent, e => e.Message.Contains("opening up again"));
    }
}
