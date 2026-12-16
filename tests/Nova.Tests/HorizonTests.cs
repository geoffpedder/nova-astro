using Microsoft.Extensions.Logging.Abstractions;
using Nova.Core.Astronomy;
using Nova.Core.Equipment;
using Nova.Server.Services;
using Opts = Microsoft.Extensions.Options.Options;

namespace Nova.Tests;

/// <summary>A site's own horizon (trees, houses): the skyline itself, reading files, and what sequences do with it.</summary>
public class LocalHorizonTests
{
    private static readonly List<HorizonPoint> Garden = [new(10, 20), new(90, 40), new(350, 10)];

    [Theory]
    [InlineData(10, 20)]
    [InlineData(50, 30)] // halfway from 10° (20) to 90° (40)
    [InlineData(0, 15)] // round past north: halfway from 350° (10) to 10° (20)
    [InlineData(360, 15)]
    [InlineData(180, 29.615)] // 90/260 of the way from 90° (40) down to 350° (10)
    public void RunsStraightFromPointToPointAllTheWayRound(double azimuth, double expected) =>
        Assert.Equal(expected, LocalHorizon.AltitudeAt(LocalHorizon.Normalize(Garden), azimuth), 3);

    [Fact]
    public void NoPointsIsLevelAndOnePointIsTheSameAllRound()
    {
        Assert.Equal(0, LocalHorizon.AltitudeAt([], 123));
        Assert.Equal(12, LocalHorizon.AltitudeAt([new(200, 12)], 17));
    }

    [Fact]
    public void CurvesThroughItsPointsWhereTheyHaveHandles()
    {
        // A tree from 100° to 140°, rounded at its top (120°, 30°) by a level handle 8° long each way.
        List<HorizonPoint> tree = [new(100, 10), new(120, 30, 8, 0), new(140, 10)];
        Assert.Equal(30, LocalHorizon.AltitudeAt(tree, 120), 6); // still through the point
        Assert.Equal(10, LocalHorizon.AltitudeAt(tree, 140), 6);
        // Fuller than the straight line on both sides, and level across the top.
        Assert.True(LocalHorizon.AltitudeAt(tree, 110) > 20.5, $"{LocalHorizon.AltitudeAt(tree, 110)}");
        Assert.True(LocalHorizon.AltitudeAt(tree, 130) > 20.5);
        Assert.Equal(LocalHorizon.AltitudeAt(tree, 119), LocalHorizon.AltitudeAt(tree, 121), 6);
        Assert.True(LocalHorizon.AltitudeAt(tree, 119.5) < 30);
        // The other sides, without handles, stay straight.
        Assert.Equal(10, LocalHorizon.AltitudeAt(tree, 300), 6);
    }

    [Theory]
    // The web page's horizonAltitude for the same horizon gives these: the two must draw and judge the same skyline.
    [InlineData(100, 15.340889)]
    [InlineData(112, 19.226392)]
    [InlineData(120, 20.792196)]
    [InlineData(135.1, 21.9)]
    [InlineData(150, 20.627022)]
    [InlineData(165, 16.432139)]
    [InlineData(175, 11.514891)]
    [InlineData(200, 7.204677)]
    [InlineData(300, 5.123989)]
    public void CurvesTheSameAsTheWebPage(double azimuth, double expected)
    {
        List<HorizonPoint> points = [new(90.2, 10.2), new(135.1, 21.9, 29, 0), new(179.9, 8.1), new(269.7, 4.1)];
        Assert.Equal(expected, LocalHorizon.AltitudeAt(points, azimuth), 5);
    }

    [Fact]
    public void HandlesTooLongForTheGapAreShortenedNotFolded()
    {
        // Handles reaching past each other: the curve still has one altitude for each direction, rising throughout.
        List<HorizonPoint> points = [new(0, 0, 40, 30), new(20, 20, 40, 30), new(180, 0)];
        var last = double.MinValue;
        for (var az = 0.0; az <= 20; az += 0.25)
        {
            var alt = LocalHorizon.AltitudeAt(points, az);
            Assert.True(double.IsFinite(alt));
            Assert.True(alt >= last - 1e-9, $"{az}°: {alt} after {last}");
            last = alt;
        }
        Assert.Equal(20, LocalHorizon.AltitudeAt(points, 20), 6);
    }

    [Fact]
    public void KeepsHandlesWhenTidying()
    {
        var tidy = LocalHorizon.Normalize([new(90, 10, 5.123, -2), new(90.01, 20, 3, 1), new(200, 5, -4, 200)]);
        Assert.Equal([new(90, 20, 3, 1), new(200, 5, 0, 90)], tidy);
    }

    [Fact]
    public void TidiesPointsUp()
    {
        var tidy = LocalHorizon.Normalize([new(360, 5), new(0, 8), new(-90, 10), new(45, 120), new(45.01, 30)]);
        Assert.Equal([new(0, 8), new(45, 90), new(270, 10)], tidy);
    }

    [Fact]
    public void ReadsHorizonFilesSkippingWhatIsntAPoint()
    {
        var points = LocalHorizon.Parse("# my garden\r\nAz Alt\r\n180;30\n0 10\n\n90,20\n// note\n270\t5.5\n");
        Assert.Equal([new(0, 10), new(90, 20), new(180, 30), new(270, 5.5)], points);
        Assert.Throws<ArgumentException>(() => LocalHorizon.Parse("azimuth altitude\nnothing here"));
    }

    [Fact]
    public void AQuickAzimuthMatchesTheFullOne()
    {
        var site = new GeoLocation(51.5, -0.1, 0);
        var utc = new DateTime(2026, 12, 15, 22, 0, 0, DateTimeKind.Utc);
        var target = new EquatorialCoordinates(5.6, 22);
        var quick = LocalHorizon.QuickAzimuth(target, Horizon.LocalSiderealDegrees(utc, site.Longitude), site.Latitude);
        Assert.Equal(LocalHorizon.AltAz(target, utc, site).Azimuth, quick, 0); // within half a degree
    }

    [Fact]
    public void TonightCountsOnlyTheTimeClearOfTheTrees()
    {
        var site = new GeoLocation(51.5, -0.1, 0);
        var night = Night.Around(new DateTime(2026, 12, 15, 22, 0, 0, DateTimeKind.Utc), site)!;
        var step = TimeSpan.FromMinutes(15);
        var samples = TargetVisibility.Samples(night, site, step);
        var capella = new EquatorialCoordinates(5.28, 46); // up all night in December
        var moon = new EquatorialCoordinates(0, 0);
        var open = TargetVisibility.For(capella, samples, site, 20, moon, step);
        var southWall = TargetVisibility.For(capella, samples, site, 20, moon, step, az => az is > 90 and < 270 ? 89 : 0);
        Assert.True(open.HoursAbove > 10);
        Assert.InRange(southWall.HoursAbove, 0.5, open.HoursAbove - 2);
    }
}

public class HorizonSequenceTests : IDisposable
{
    private readonly string _config = Path.Combine(Path.GetTempPath(), "nova-tests-" + Guid.NewGuid().ToString("N"));
    private const double Latitude = 51.5;
    private const double Longitude = -0.1;
    private static readonly GeoLocation Here = new(Latitude, Longitude, 0);

    public void Dispose()
    {
        if (Directory.Exists(_config)) Directory.Delete(_config, recursive: true);
    }

    private async Task<(SequencerService Sequencer, SiteService Sites)> SetUpAsync(bool connect = true)
    {
        var options = Opts.Create(new NovaOptions
        {
            Backend = "Simulator", ConfigDirectory = _config, ImageDirectory = Path.Combine(_config, "images"), SolveExposureSeconds = 0,
            Phd2AutoConnect = false,
        });
        var hub = new NullHubContext();
        var log = new ActivityLog(hub, NullLogger<ActivityLog>.Instance);
        var equipment = new EquipmentService(options, log);
        var optics = new OpticsService(equipment, options, log);
        var imaging = new ImagingService(equipment, optics, log, hub, options);
        var solver = new PlateSolveService(equipment, imaging, optics, log, options);
        var sites = new SiteService(equipment, options, log);
        await sites.SetSunAvoidanceAsync(0, CancellationToken.None);
        var sequencer = new SequencerService(equipment, imaging, solver, new AutofocusService(equipment, imaging, log, options),
            new GuiderService(options, log), sites, log, options);
        // Saved before connecting: saving with a mount connected checks its location again over the next 20 s.
        await sites.SaveAsync(new Site("Garden", Latitude, Longitude, 0), null, CancellationToken.None);
        if (!connect) return (sequencer, sites);
        await equipment.ConnectAsync(CancellationToken.None);
        await equipment.Mount!.SetSiteAsync(Here, DateTimeOffset.UtcNow, CancellationToken.None);
        await equipment.Mount.UnparkAsync(CancellationToken.None);
        return (sequencer, sites);
    }

    /// <summary>A target the given hours east of the meridian, high up at Dec +40°.</summary>
    private static SequenceTarget Up(string name, double hoursEast = 1)
    {
        var lst = Horizon.LocalSiderealDegrees(DateTime.UtcNow, Longitude) / 15;
        var j2000 = Precession.JNowToJ2000(new EquatorialCoordinates((lst + hoursEast + 24) % 24, 40), DateTime.UtcNow);
        return new SequenceTarget(name, j2000.RaHours.ToString("0.####"), j2000.DecDegrees.ToString("0.####"));
    }

    private static Sequence Night(params (SequenceTarget Target, int Frames)[] targets) => new(
        "Night", null, new SequenceStart(CoolCamera: false, CenterTarget: true, Autofocus: false, StartGuiding: false), [],
        Dither: new SequenceDither(EveryFrames: 0), Autofocus: new SequenceAutofocus(TemperatureChange: null, HfrIncreasePercent: null),
        MeridianFlip: new SequenceMeridianFlip(Enabled: false),
        Targets: targets.Select(t => new SequenceTargetPlan(t.Target, [new SequenceRow("L", 0.2, t.Frames)])).ToList());

    private static async Task<SequencerStatus> WaitForEnd(SequencerService sequencer, int seconds = 60)
    {
        for (var i = 0; i < seconds * 20 && sequencer.Running; i++) await Task.Delay(50);
        Assert.False(sequencer.Running, "the sequence didn't finish");
        return sequencer.Status!;
    }

    private static async Task Until(Func<bool> condition, string what, int seconds = 30)
    {
        for (var i = 0; i < seconds * 20 && !condition(); i++) await Task.Delay(50);
        Assert.True(condition(), what);
    }

    /// <summary>
    /// A wall (89°) from just behind the target round to where it will be in <paramref name="minutes"/>/2 minutes,
    /// level everywhere else: it's behind the wall now, out again a few minutes later.
    /// </summary>
    private static List<HorizonPoint> WallInFrontOf(SequenceTarget target, double minutes = 4)
    {
        var now = LocalHorizon.AltAz(target.Coordinates, DateTime.UtcNow, Here).Azimuth;
        var later = LocalHorizon.AltAz(target.Coordinates, DateTime.UtcNow.AddMinutes(minutes), Here).Azimuth;
        var middle = now + (((later - now + 540) % 360) - 180) / 2; // halfway, the short way round
        var (from, to) = later > now ? (now - 1, middle) : (middle, now + 1);
        return [new(from - 0.1, -5), new(from, 89), new(to, 89), new(to + 0.1, -5)];
    }

    [Fact]
    public async Task EditingASiteKeepsItsHorizon()
    {
        var (_, sites) = await SetUpAsync(connect: false);
        await sites.SetHorizonAsync("Garden", [new(90, 20), new(270, 10)], 2, CancellationToken.None);
        await sites.SaveAsync(new Site("Back garden", Latitude, Longitude, 12), "Garden", CancellationToken.None);

        var site = sites.ActiveSite!;
        Assert.Equal("Back garden", site.Name);
        Assert.Equal([new(90, 20), new(270, 10)], site.Horizon);
        Assert.Equal(2, site.HorizonMargin);
        Assert.Equal(17, site.HorizonLimit()!(180), 6); // halfway from 20 down to 10, plus the margin

        await sites.SetHorizonAsync("Back garden", [], 0, CancellationToken.None);
        Assert.Null(sites.ActiveSite!.Horizon);
        Assert.Null(sites.ActiveSite.HorizonLimit());
        await Assert.ThrowsAsync<ArgumentException>(() => sites.SetHorizonAsync("Back garden", [], 25, CancellationToken.None));
    }

    [Fact]
    public async Task KeepsLabelsWithTheSiteWhereverTheyArePlaced()
    {
        var (_, sites) = await SetUpAsync(connect: false);
        // Labels anywhere: not on a point, above the skyline, past 360°; blank ones dropped, text trimmed.
        await sites.SetHorizonAsync("Garden", [new(90, 20)], 0, CancellationToken.None,
            [new("  Big oak ", 200.04, 35), new("House", 370, 8), new(" ", 10, 10)]);
        Assert.Equal([new("House", 10, 8), new("Big oak", 200, 35)], sites.ActiveSite!.HorizonLabels);

        // Kept when the site's details are edited, and when the points are saved without saying anything about labels.
        await sites.SaveAsync(new Site("Back garden", Latitude, Longitude, 12), "Garden", CancellationToken.None);
        await sites.SetHorizonAsync("Back garden", [new(90, 25)], 0, CancellationToken.None);
        Assert.Equal(2, sites.ActiveSite!.HorizonLabels!.Count);

        // Saved empty: gone.
        await sites.SetHorizonAsync("Back garden", [], 0, CancellationToken.None, []);
        Assert.Null(sites.ActiveSite!.HorizonLabels);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            sites.SetHorizonAsync("Back garden", [], 0, CancellationToken.None, [new(new string('x', 41), 0, 0)]));
    }

    [Fact]
    public async Task SkipsATargetThatNeverClearsTheTrees()
    {
        var (sequencer, sites) = await SetUpAsync();
        await sites.SetHorizonAsync("Garden", [new(0, 89)], 0, CancellationToken.None); // a wall all round
        Assert.True(sequencer.Start(Night((Up("Hidden"), 2)), out var error), error);

        var status = await WaitForEnd(sequencer);
        Assert.Equal("Skipped", status.Targets!.Single().State);
        Assert.Contains("clear of your horizon", status.Targets[0].Note);
        Assert.Equal(0, status.FramesDone);
    }

    [Fact]
    public async Task WaitsForATargetBehindATreeAtTheStart()
    {
        var (sequencer, sites) = await SetUpAsync();
        var target = Up("Behind");
        await sites.SetHorizonAsync("Garden", WallInFrontOf(target), 0, CancellationToken.None);
        Assert.True(sequencer.Start(Night((target, 2), (Up("Next", -2), 1)), out var error), error);

        await Until(() => sequencer.Status?.Step == "Waiting", "it didn't wait");
        Assert.Contains("clear of your horizon", sequencer.Status!.Message);
        sequencer.SkipTarget();

        var status = await WaitForEnd(sequencer);
        Assert.Equal(["Skipped", "Done"], status.Targets!.Select(t => t.State));
    }

    [Fact]
    public async Task WaitsWhenATargetGoesBehindATreeForAWhile()
    {
        var (sequencer, sites) = await SetUpAsync();
        var target = Up("Passing");
        Assert.True(sequencer.Start(Night((target, 500), (Up("Next", -2), 1)), out var error), error);
        await Until(() => sequencer.Status?.FramesDone >= 1, "no frames");

        await sites.SetHorizonAsync("Garden", WallInFrontOf(target), 0, CancellationToken.None);
        await Until(() => sequencer.Status?.Message?.Contains("behind your horizon") == true, "it didn't wait behind the tree");
        Assert.Equal("Waiting", sequencer.Status!.Step);
        sequencer.SkipTarget();

        var status = await WaitForEnd(sequencer);
        Assert.Equal(["Skipped", "Done"], status.Targets!.Select(t => t.State));
    }

    [Fact]
    public async Task MovesOnWhenATargetGoesBehindTheTreesForGood()
    {
        var (sequencer, sites) = await SetUpAsync();
        Assert.True(sequencer.Start(Night((Up("Going"), 500), (Up("Next"), 1)), out var error), error);
        await Until(() => sequencer.Status?.FramesDone >= 1, "no frames");

        await sites.SetHorizonAsync("Garden", [new(0, 89)], 0, CancellationToken.None);
        var status = await WaitForEnd(sequencer);
        Assert.Equal("Stopped", status.Targets![0].State);
        Assert.Equal("it went behind your horizon", status.Targets[0].Note);
        Assert.Equal("Skipped", status.Targets[1].State); // the next target is behind the wall too
    }
}
