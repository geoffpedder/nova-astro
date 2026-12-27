using Microsoft.Extensions.Logging.Abstractions;
using Nova.Core.Equipment;
using Nova.Core.Guiding;
using Nova.Core.Imaging;
using Nova.Server.Services;
using Opts = Microsoft.Extensions.Options.Options;

namespace Nova.Tests;

/// <summary>The Monitoring tab: what's remembered of the session, and the items added to it.</summary>
public sealed class MonitoringTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "nova-monitoring-" + Guid.NewGuid().ToString("N"));
    private readonly ActivityLog _log = new(new NullHubContext(), NullLogger<ActivityLog>.Instance);
    private readonly DateTime _evening = new(2026, 12, 27, 22, 0, 0, DateTimeKind.Utc);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    private MonitoringRecorder Recorder(MonitoringHistory history) =>
        new(history, _log, new SystemStatsService(Opts.Create(new NovaOptions { ConfigDirectory = _folder })), NullLogger<MonitoringRecorder>.Instance);

    private Observation Seen(DateTime utc, bool connected = true, SequencerStatus? sequence = null, AutofocusStatus? focus = null,
        GuiderState guider = GuiderState.Guiding, int? sinceDither = null, double rms = 0.6, IReadOnlyList<LogEntry>? log = null) =>
        new(utc, connected, new Dictionary<string, double> { ["rms"] = rms }, new Dictionary<string, string> { ["guider"] = guider.ToString() },
            guider, sinceDither, sequence, focus, log ?? []);

    private SequencerStatus Sequence(DateTime started, string state = "Running", DateTime? finished = null, int done = 0,
        string? target = "M 31", int flips = 0, string message = "", string name = "LRGB") =>
        new(state, name, target, "Exposing", message, false, done, 40, [], null, null, 0, 0, 0, started, null, finished, flips);

    private static AutofocusStatus Focus(DateTime started, bool running, bool? ok) =>
        new(running, ok == false ? "No usable curve" : "", ok, 25000, [], null, 25010, 1.85, 4.5, "L", started);

    private static long Ms(DateTime utc) => new DateTimeOffset(utc).ToUnixTimeMilliseconds();

    [Fact]
    public void TakesAReadingEveryTenSecondsAndNoneWhileDisconnected()
    {
        var history = new MonitoringHistory();
        var recorder = Recorder(history);
        for (var s = 0; s < 60; s++) recorder.Observe(Seen(_evening.AddSeconds(s), rms: s));
        for (var s = 60; s < 120; s++) recorder.Observe(Seen(_evening.AddSeconds(s), connected: false));
        recorder.Observe(Seen(_evening.AddSeconds(120), rms: 120));

        var all = history.Get();
        Assert.Equal(new[] { 0, 10, 20, 30, 40, 50, 120 }.Select(s => Ms(_evening.AddSeconds(s))), all.Times);
        Assert.Equal([0, 10, 20, 30, 40, 50, 120], all.Values["rms"]);
        Assert.All(all.Words["guider"], w => Assert.Equal("Guiding", w));
    }

    [Fact]
    public void AStatusAFewMillisecondsEarlyStillCountsAsTenSeconds()
    {
        var history = new MonitoringHistory();
        var recorder = Recorder(history);
        recorder.Observe(Seen(_evening));
        for (var s = 1; s <= 30; s++) recorder.Observe(Seen(_evening.AddSeconds(s).AddMilliseconds(-20 * s)));
        Assert.Equal(4, history.Get().Times.Count);
    }

    [Fact]
    public void KeepsWhenASequenceStartedPausedAndEnded()
    {
        var history = new MonitoringHistory();
        var recorder = Recorder(history);
        var start = _evening.AddSeconds(5);
        recorder.Observe(Seen(_evening));
        recorder.Observe(Seen(start, sequence: Sequence(start)));
        var running = Assert.Single(history.Get().Sequences);
        Assert.Equal((Ms(start), "LRGB", "Running", null), (running.Id, running.Name, running.State, running.End));

        recorder.Observe(Seen(start.AddSeconds(60), sequence: Sequence(start, "Paused", done: 3)));
        recorder.Observe(Seen(start.AddSeconds(90), sequence: Sequence(start, done: 3)));
        var end = start.AddSeconds(200);
        for (var s = 0; s < 5; s++) recorder.Observe(Seen(end.AddSeconds(s), sequence: Sequence(start, "Done", end, 40)));

        var all = history.Get();
        var done = Assert.Single(all.Sequences);
        Assert.Equal(("Done", Ms(end), 40, 40), (done.State, done.End, done.FramesDone, done.FramesTotal));
        Assert.Equal(["target", "paused", "resumed"], all.Events.Select(e => e.Kind));
    }

    [Fact]
    public void AFailedSequenceSaysWhyAndTheNextIsItsOwn()
    {
        var history = new MonitoringHistory();
        var recorder = Recorder(history);
        recorder.Observe(Seen(_evening));
        recorder.Observe(Seen(_evening.AddSeconds(1), sequence: Sequence(_evening)));
        recorder.Observe(Seen(_evening.AddSeconds(9), sequence: Sequence(_evening, "Failed", _evening.AddSeconds(8), message: "The camera went away")));
        recorder.Observe(Seen(_evening.AddSeconds(31), sequence: Sequence(_evening.AddSeconds(30), name: "SHO")));

        var sequences = history.Get().Sequences;
        Assert.Equal(["LRGB", "SHO"], sequences.Select(s => s.Name));
        Assert.Equal(["Failed", "Running"], sequences.Select(s => s.State));
        Assert.Equal("The camera went away", sequences[0].Message);
    }

    [Fact]
    public void WhatHappensIsRecordedOnce()
    {
        var history = new MonitoringHistory();
        var recorder = Recorder(history);
        var t = _evening;
        void Tick(SequencerStatus? sequence = null, AutofocusStatus? focus = null, GuiderState guider = GuiderState.Guiding, int? sinceDither = null)
        {
            recorder.Observe(Seen(t, sequence: sequence ?? Sequence(_evening), focus: focus, guider: guider, sinceDither: sinceDither));
            t = t.AddSeconds(1);
        }

        Tick();
        for (var i = 0; i < 3; i++) Tick(focus: Focus(_evening, running: true, ok: null));
        for (var i = 0; i < 3; i++) Tick(focus: Focus(_evening, running: false, ok: true));
        var focused = Focus(_evening, running: false, ok: true);
        for (var i = 0; i < 4; i++) Tick(focus: focused, sinceDither: i); // the dither moves back in the guide graph
        for (var i = 0; i < 4; i++) Tick(focus: focused, sinceDither: i); // another
        for (var i = 0; i < 3; i++) Tick(focus: focused, guider: GuiderState.LostLock);
        for (var i = 0; i < 3; i++) Tick(focus: focused, sequence: Sequence(_evening, flips: 1));
        for (var i = 0; i < 3; i++) Tick(focus: focused, sequence: Sequence(_evening, flips: 1, target: "M 42"));
        // A second run that starts and fails between two looks.
        for (var i = 0; i < 3; i++) Tick(focus: Focus(_evening.AddSeconds(20), running: false, ok: false), sequence: Sequence(_evening, flips: 1, target: "M 42"));

        var events = history.Get().Events;
        Assert.Equal(["target", "autofocus", "dither", "dither", "lost", "flip", "target", "autofocus"], events.Select(e => e.Kind));
        Assert.Equal("Autofocus: 25010, HFR 1.85", events[1].Text);
        Assert.Equal("M 42", events[6].Text);
        Assert.Equal("Autofocus failed: No usable curve", events[7].Text);
    }

    [Fact]
    public void WarningsAndErrorsAreKeptWhileTheEquipmentIsConnected()
    {
        var history = new MonitoringHistory();
        var recorder = Recorder(history);
        _log.Warn("Before connecting");
        recorder.Observe(Seen(_evening, connected: false, log: _log.Recent));
        recorder.Observe(Seen(_evening.AddSeconds(1), log: _log.Recent));
        _log.Info("Only information");
        _log.Warn("Clouds?");
        recorder.Observe(Seen(_evening.AddSeconds(2), log: _log.Recent));
        recorder.Observe(Seen(_evening.AddSeconds(3), log: _log.Recent));
        _log.Error("The camera went away");
        recorder.Observe(Seen(_evening.AddSeconds(4), connected: false, log: _log.Recent));
        _log.Warn("After disconnecting");
        recorder.Observe(Seen(_evening.AddSeconds(5), connected: false, log: _log.Recent));

        var events = history.Get().Events;
        Assert.Equal([("warn", "Clouds?"), ("error", "The camera went away")], events.Select(e => (e.Kind, e.Text)));
    }

    [Fact]
    public void OnlyLightFramesAreRecorded()
    {
        var history = new MonitoringHistory();
        var recorder = Recorder(history);
        SavedFrame Frame(FrameType? type, double? hfr) => new(
            new ImageInfo(1, DateTime.UtcNow, 60, 100, 100, 100, 100, new ImageStatistics(0, 0, 0, 0, 0), "/x.fits", null,
                new StarSummary(120, hfr, 3.1, 4.2, 5.4)), type, "M 31", "Ha");
        foreach (var type in new FrameType?[] { FrameType.Light, FrameType.Dark, FrameType.Flat, FrameType.Bias, null }) recorder.Frame(Frame(type, 2.345));
        recorder.Frame(Frame(FrameType.Light, double.NaN)); // no stars to measure

        var frames = history.Get().Frames;
        Assert.Equal(3, frames.Count);
        Assert.Contains(frames, f => f is { Target: "M 31", Filter: "Ha", Seconds: 60, Stars: 120, Hfr: 2.34 or 2.35 });
        Assert.Contains(frames, f => f.Hfr is null);
    }

    [Fact]
    public async Task ASavedFrameIsAnnouncedAndOneOnlyLookedAtIsNot()
    {
        var options = Opts.Create(new NovaOptions { Backend = "Simulator", ConfigDirectory = _folder, ImageDirectory = Path.Combine(_folder, "images") });
        await using var equipment = new EquipmentService(options, _log);
        var imaging = new ImagingService(equipment, new OpticsService(equipment, options, _log), _log, new NullHubContext(), options);
        await equipment.EnsureProviderConnectedAsync(CancellationToken.None);
        await equipment.ConnectAsync(CancellationToken.None);
        var saved = new List<SavedFrame>();
        imaging.FrameSaved += saved.Add;

        await imaging.CaptureAsync(0.1, save: false, CancellationToken.None, target: "M 31");
        Assert.Empty(saved);
        await imaging.CaptureAsync(0.1, save: true, CancellationToken.None, target: "M 31");
        Assert.Equal("M 31", Assert.Single(saved).Target);
        Assert.NotNull(saved[0].Info.SavedPath);
    }

    [Fact]
    public void TheGuidingFigureIsOfTheLastSteadySteps()
    {
        // A long good spell, then 30 bad steps, some of them while settling.
        var steps = Enumerable.Range(0, 200).Select(_ => new GuidePoint(0.1, 0.1))
            .Concat(Enumerable.Range(0, 30).Select(_ => new GuidePoint(0.6, 0.8)))
            .Concat(Enumerable.Range(0, 5).Select(i => new GuidePoint(9, 9, Settling: true, Dither: i == 0))).ToList();
        var rms = Observation.GuideRms(steps)!.Value;
        Assert.Equal((0.6, 0.8, 1.0), (Math.Round(rms.Ra, 6), Math.Round(rms.Dec, 6), Math.Round(rms.Total, 6)));
        Assert.Null(Observation.GuideRms([new GuidePoint(1, 1, Settling: true)]));
    }

    private static Dictionary<string, double> Numbers(string name, double value) => new() { [name] = value };
    private static readonly Dictionary<string, string> NoWords = [];

    [Fact]
    public void WhatIsntThereIsAGapNotANumber()
    {
        var history = new MonitoringHistory();
        history.Sample(1000, Numbers("sensor", -10), NoWords);
        history.Sample(2000, Numbers("w:Temperature (°C)", 3.5), new Dictionary<string, string> { ["safety"] = "Safe" });

        var all = history.Get();
        Assert.Equal([-10, null], all.Values["sensor"]);
        Assert.Equal([null, 3.5], all.Values["w:Temperature (°C)"]);
        Assert.Equal(new[] { null, "Safe" }, all.Words["safety"]);
    }

    [Fact]
    public void ThePageGetsOnlyWhatsNewAndEverythingAfterNovaRestarted()
    {
        var history = new MonitoringHistory();
        var recorder = Recorder(history);
        recorder.Observe(Seen(_evening, sequence: Sequence(_evening)));
        var first = history.Get();
        Assert.True(first.Whole);
        var nothing = history.Get(first.Cursor);
        Assert.Equal((false, first.Cursor), (nothing.Whole, nothing.Cursor));
        Assert.Empty(nothing.Times);
        Assert.Empty(nothing.Values);
        Assert.Empty(nothing.Sequences);
        Assert.Empty(nothing.Events);

        // A frame is recorded after its exposure, so its time is before readings the page already has.
        history.Add(new HistoryFrame(Ms(_evening) - 60_000, "M 31", "L", 60, 2.1, 200));
        recorder.Observe(Seen(_evening.AddSeconds(10), sequence: Sequence(_evening, done: 1)));
        var next = history.Get(first.Cursor);
        Assert.False(next.Whole);
        Assert.Equal([Ms(_evening.AddSeconds(10))], next.Times);
        Assert.Equal([0.6], next.Values["rms"]);
        Assert.Single(next.Frames);
        Assert.Equal(1, Assert.Single(next.Sequences).FramesDone);

        Assert.True(new MonitoringHistory().Get(next.Cursor).Whole);
        foreach (var nonsense in new[] { "", "nonsense", "....", next.Cursor + "9999", next.Cursor + ".1", next.Cursor.Replace(".", ".-") })
            Assert.True(history.Get(nonsense).Whole, nonsense);
    }

    [Fact]
    public void OnlyTheLastTwoDaysAreKept()
    {
        var history = new MonitoringHistory();
        var day = TimeSpan.FromDays(1);
        var start = Ms(_evening);
        void Reading(TimeSpan after, string name) => history.Sample(start + (long)after.TotalMilliseconds, Numbers(name, after.TotalHours), NoWords);

        history.Add(new HistoryFrame(start, "M 31", "L", 60, 2.1, 200));
        history.Add(new HistoryEvent(start, "warn", "Clouds?"));
        history.Set(new HistorySequence(start, "Over", start + 1000, "Done", 1, 1));
        var old = history.Get().Cursor;
        Reading(TimeSpan.Zero, "early");
        Reading(day, "late");
        var kept = history.Get().Cursor;
        Reading(day * 2.5, "late");

        var all = history.Get();
        Assert.Equal([start + (long)day.TotalMilliseconds, start + (long)(day * 2.5).TotalMilliseconds], all.Times);
        Assert.Equal([24, 60], all.Values["late"]);
        Assert.False(all.Values.ContainsKey("early"));
        Assert.Empty(all.Frames);
        Assert.Empty(all.Events);
        Assert.Empty(all.Sequences);
        // What was dropped had all been seen by one page, and not by another.
        Assert.Equal([60], history.Get(kept).Values["late"]);
        Assert.True(history.Get(old).Whole);
    }

    [Fact]
    public void ASequenceStillRunningIsKeptHoweverLongItsBeenGoing()
    {
        var history = new MonitoringHistory();
        history.Set(new HistorySequence(1, "Long", null, "Running", 1, 1000));
        history.Sample(1, Numbers("rms", 1), NoWords);
        history.Sample((long)TimeSpan.FromDays(4).TotalMilliseconds, Numbers("rms", 1), NoWords);
        Assert.Single(history.Get().Sequences);
        Assert.Single(history.Get().Times);
    }

    [Fact]
    public void AClockSetBackStartsAgainUnlessItsByAMomentOnly()
    {
        var history = new MonitoringHistory();
        var recorder = Recorder(history);
        recorder.Observe(Seen(_evening));
        var cursor = history.Get().Cursor;
        recorder.Observe(Seen(_evening.AddSeconds(-1)));
        recorder.Observe(Seen(_evening.AddSeconds(10)));
        Assert.False(history.Get(cursor).Whole);
        Assert.Equal(2, history.Get().Times.Count);

        recorder.Observe(Seen(_evening.AddHours(-2)));
        Assert.Equal([Ms(_evening.AddHours(-2))], history.Get(cursor).Times);
        Assert.True(history.Get(cursor).Whole);
    }

    // ---------- The items ----------
    private const string Asi = "ZWO CCD ASI2600MC Pro";

    private NovaOptions Options(int indiPort = 0) =>
        new() { Backend = indiPort > 0 ? "Indi" : "Simulator", IndiHost = "127.0.0.1", IndiPort = indiPort, ConfigDirectory = _folder };

    private MonitoringItems Items(EquipmentService? equipment = null) =>
        new(Opts.Create(Options()), equipment ?? new EquipmentService(Opts.Create(Options()), _log), _log);

    [Fact]
    public void TheItemsStartEmptyAndAreKeptInTheirOrder()
    {
        var items = Items();
        Assert.Empty(items.Items);
        MonitoringItem guiding = new("guiding", Chart: true), heater = new(null, Asi, "CCD_CONTROLS", "AntiDewHeater", "AntiDewHeater");
        items.Set([guiding, heater]);
        Assert.Equal([guiding, heater], Items().Items);
        items.Set([heater, guiding with { Chart = false }]);
        Assert.Equal([heater, guiding with { Chart = false }], Items().Items);
        items.Set([]);
        Assert.Empty(Items().Items);
    }

    [Fact]
    public void ItemsThatMakeNoSenseAreRefusedAndTheOldOnesStay()
    {
        var items = Items();
        items.Set([new("guiding")]);
        Assert.Throws<ArgumentException>(() => items.Set([new("cpu"), new("cpu", Chart: true)]));
        Assert.Throws<ArgumentException>(() => items.Set([new()]));
        Assert.Throws<ArgumentException>(() => items.Set([null!]));
        Assert.Throws<ArgumentException>(() => items.Set([new(" ")]));
        Assert.Throws<ArgumentException>(() => items.Set([new("cpu", Asi, "CCD_CONTROLS", "Gain")]));
        Assert.Throws<ArgumentException>(() => items.Set([new(null, Asi)]));
        Assert.Throws<ArgumentException>(() => items.Set([new(new string('x', 1000))]));
        Assert.Throws<ArgumentException>(() => items.Set(Enumerable.Range(0, MonitoringItems.Most + 1).Select(i => new MonitoringItem($"r{i}")).ToList()));
        Assert.Equal("guiding", Assert.Single(items.Items).Id);
        items.Set(Enumerable.Range(0, MonitoringItems.Most).Select(i => new MonitoringItem($"r{i}")).ToList());
        Assert.Equal(MonitoringItems.Most, Items().Items.Count);
    }

    [Fact]
    public void AnUnreadableItemsFileIsIgnoredWithAWarning()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "monitoring.json"), "{ not json");
        Assert.Empty(Items().Items);
        Assert.Contains(_log.Recent, e => e.Level == "warn" && e.Message.Contains("monitoring.json"));
    }

    /// <summary>A status with nothing in it but the Monitoring tab's.</summary>
    private static StatusSnapshot StatusWith(MonitoringStatus? monitoring) => new("Indi", true, true, true, [], new EquipmentSelection(),
        null, null, null, null, null,
        new GuiderStatus("", false, GuiderState.Stopped, false, null, null, null, null, new GuideStats(0, 0, 0, 0, 0, 0, "px"), [], [], null, false, null, false, null),
        [], null!, new SiteStatus([], null, null, false, DateTime.UtcNow), null!, new AutofocusInfo(false, null!, null), null!, null,
        new SequencerInfo(false, null, []), null!, null!, [], null, null, new Dictionary<string, string>(), Monitoring: monitoring);

    [Fact]
    public void TheReadingsAreRecordedUnderTheNamesThePageKnows()
    {
        var blank = StatusWith(null);
        var status = blank with
        {
            Guider = blank.Guider with
            {
                Connected = true, State = GuiderState.Guiding, Stats = new GuideStats(0.3, 0.4, 0.5, 1, 1, 100, "arcsec"),
                History = [new GuidePoint(9, 9, Settling: true, Dither: true), new GuidePoint(0.6, 0.8), new GuidePoint(-0.6, -0.8)],
            },
            Camera = new CameraStatus("Camera", true, CameraState.Idle, new CameraControls(new CoolerStatus(true, true, -9.96, -10, 42), null, null, null, null)),
            Focuser = new FocuserStatus("Focuser", true, true, 25000, 0, 50000, false, 8.2, []),
            FilterWheel = new FilterWheelStatus("Wheel", true, 2, ["L", "R", "G"], false),
            // The pole of 2000: where it is now is a little off the pole, so not quite as high as the latitude.
            Mount = new MountStatus("Mount", true, MountState.Tracking, 3, 90, "", "", "", "", PierSide.West),
            Site = blank.Site with { MountLocation = new GeoLocation(51.5, 0, 0) },
            Rotator = new RotatorStatus("Rotator", true, 40, false),
            Roof = new RoofStatus("Roof", true, RoofState.Open, null, null),
            Weather = new WeatherStatus("Weather", true, WeatherSafety.Safe, [new WeatherReading("WIND", "Wind (kph)", 6, WeatherSafety.Safe)], null),
            Sequencer = new SequencerInfo(true, Sequence(_evening, done: 3), []),
        };
        var seen = Observation.From(status, [], _evening);
        Assert.Equal(2, seen.StepsSinceDither);
        var history = new MonitoringHistory();
        Recorder(history).Observe(seen, new SystemStats(12, 4, 1, 55, 1_000, 4_000, 100, [new DiskStats("Mini PC", "/", 9, 9), new DiskStats("USB", "/usb", 9, 5_000_000_000)], 1, "pc"));

        var all = history.Get();
        Assert.Equal(new SortedDictionary<string, double?>
        {
            ["rms"] = 1, ["rmsRa"] = 0.6, ["rmsDec"] = 0.8, ["rmsLong"] = 0.5, ["rmsLongRa"] = 0.3, ["rmsLongDec"] = 0.4,
            ["sensor"] = -10, ["sensorTarget"] = -10, ["coolerPower"] = 42, ["focuser"] = 25000, ["focuserTemp"] = 8.2, ["altitude"] = 51.4,
            ["rotator"] = 40, ["w:Wind (kph)"] = 6, ["framesDone"] = 3, ["framesTotal"] = 40,
            ["cpu"] = 12, ["cpuTemp"] = 55, ["memory"] = 25, ["diskFree"] = 5,
        }, new SortedDictionary<string, double?>(all.Values.ToDictionary(c => c.Key, c => c.Value[0])));
        Assert.Equal(new SortedDictionary<string, string?>
        {
            ["guider"] = "Guiding", ["filter"] = "R", ["mount"] = "Tracking", ["pier"] = "West", ["roof"] = "Open", ["safety"] = "Safe",
            ["sequence"] = "Running", ["target"] = "M 31", ["step"] = "Exposing",
        }, new SortedDictionary<string, string?>(all.Words.ToDictionary(c => c.Key, c => c.Value[0])));
    }

    [Fact]
    public async Task ADriversValuesAreReadAndRecordedFromWhenTheyreAdded()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        // The fake camera's properties, one that can't be shown, and some that go away when its gain is set.
        string[] more =
        [
            $"""<defBLOBVector device="{Asi}" name="CCD1" state="Idle" perm="ro"><defBLOB name="CCD1"/></defBLOBVector>""",
            $"""<setBLOBVector device="{Asi}" name="CCD1" state="Ok"><oneBLOB name="CCD1" size="3" format=".fits">AAAA</oneBLOB></setBLOBVector>""",
            $"""<defTextVector device="{Asi}" name="FIRMWARE" state="Ok" perm="ro"><defText name="VERSION">1.30</defText></defTextVector>""",
            $"""<defNumberVector device="{Asi}" name="FAN" label="Fan" state="Ok" perm="ro"><defNumber name="SPEED" label="Speed" format="%.0f" min="0" max="100" step="1">61.6</defNumber></defNumberVector>""",
        ];
        using var server = new IndiClientTests.FakeIndiServer([.. IndiClientTests.AsiCamera, .. more], line => line.Contains("Gain")
            ? [$"""<delProperty device="{Asi}" name="FAN"/>""", $"""<setSwitchVector device="{Asi}" name="CONNECTION" state="Idle"><oneSwitch name="CONNECT">Off</oneSwitch><oneSwitch name="DISCONNECT">On</oneSwitch></setSwitchVector>"""]
            : []);
        await using var equipment = new EquipmentService(Opts.Create(Options(server.Port)), _log);
        await equipment.EnsureProviderConnectedAsync(cts.Token);
        while (equipment.Provider.Settings!.GetProperty(Asi, "FAN") is null) await Task.Delay(20, cts.Token);

        var items = Items(equipment);
        MonitoringItem fan = new(null, Asi, "FAN", "SPEED"), kind = new(null, Asi, "CCD_FRAME_TYPE"), port = new(null, Asi, $"{Asi}ICE_PORT", "PORT"),
            firmware = new(null, Asi, "FIRMWARE", "VERSION"), ra = new(null, Asi, "TARGET", "RA"), cooler = new(null, Asi, "CCD_COOLER"), image = new(null, Asi, "CCD1", "CCD1"),
            none = new(null, Asi, "NOPE", "NOPE"), elsewhere = new(null, "Another camera", "FAN", "SPEED");
        items.Set([kind, port, ra, cooler, image, none, elsewhere]);

        var values = items.Status.Values;
        Assert.Equal(new MonitoringValue("FRAME_DARK", null), values[kind.Id]);
        Assert.Equal(new MonitoringValue("/dev/ttyUSB0", null), values[port.Id]);
        Assert.Equal(5.588138, values[ra.Id].Number);
        Assert.Contains(":", values[ra.Id].Text);
        Assert.Equal([kind.Id, port.Id, ra.Id], values.Keys); // not write-only, image data, or what isn't there

        // Added later: there's nothing of it before.
        var history = new MonitoringHistory();
        var recorder = Recorder(history);
        void Record(int second)
        {
            var now = Seen(_evening.AddSeconds(second));
            var status = StatusWith(items.Status);
            var seen = Observation.From(status, [], now.Utc);
            recorder.Observe(now with { Values = seen.Values, Words = seen.Words });
        }
        Record(0);
        items.Set([kind, fan, ra, firmware]);
        Record(10);
        // As it's shown: the driver gives a whole number.
        Assert.Equal([null, 62], history.Get().Values["i:" + fan.Id]);
        Assert.False(history.Get().Words.ContainsKey("i:" + fan.Id));
        Assert.Equal(new[] { "FRAME_DARK", "FRAME_DARK" }, history.Get().Words["i:" + kind.Id]);
        Assert.Equal(2, history.Get().Words["i:" + ra.Id].Length);
        Assert.Equal(new[] { null, "1.30" }, history.Get().Words["i:" + firmware.Id]); // text, though it looks like a number

        // The device goes: nothing rather than the last value it had.
        await equipment.Provider.Settings.SetPropertyAsync(Asi, "CCD_CONTROLS", new Dictionary<string, string> { ["Gain"] = "120" }, cts.Token);
        while (items.Status.Values.Count > 0) await Task.Delay(20, cts.Token);
    }
}
