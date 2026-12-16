using System.Text.Json;
using Microsoft.Extensions.Options;
using Nova.Core.Astronomy;
using Nova.Core.Equipment;

namespace Nova.Server.Services;

/// <summary>A named observing location, e.g. "Home" or "Dark site". Longitude is +E, -180..180.</summary>
/// <param name="Horizon">The site's own horizon (trees, houses), or null for a level one.</param>
/// <param name="HorizonMargin">Degrees kept clear above <paramref name="Horizon"/>, for setting up a little differently.</param>
/// <param name="HorizonLabels">Names put round the sky ("House", "Big oak"), to help find your way; null for none.</param>
public sealed record Site(string Name, double Latitude, double Longitude, double Elevation,
    IReadOnlyList<HorizonPoint>? Horizon = null, double HorizonMargin = 0, IReadOnlyList<HorizonLabel>? HorizonLabels = null)
{
    public GeoLocation Location => new(Latitude, Longitude, Elevation);

    /// <summary>
    /// The lowest altitude a target can be imaged at in a direction (its horizon plus the margin), or null with no
    /// horizon of its own.
    /// </summary>
    public Func<double, double>? HorizonLimit() =>
        Horizon is { Count: > 0 } points ? azimuth => LocalHorizon.AltitudeAt(points, azimuth) + HorizonMargin : null;
}

/// <param name="MountLocation">Where the connected mount says it is.</param>
/// <param name="MountMismatch">The mount reports a location that isn't the active site.</param>
/// <param name="ServerUtc">The mini PC's clock, so the browser can spot a wrong clock.</param>
/// <param name="SunAvoidance">Degrees around the Sun the telescope won't be pointed while it's up.</param>
/// <param name="SunProtection">Whether Sun protection is on (off for indoor testing; the degrees are kept).</param>
/// <param name="SunAltitude">The Sun's altitude now, when the site is known.</param>
/// <param name="SettleSeconds">How long the mount is left to settle after every GoTo, before anything else.</param>
public sealed record SiteStatus(
    IReadOnlyList<Site> Sites, string? Active, GeoLocation? MountLocation, bool MountMismatch, DateTime ServerUtc,
    double SunAvoidance = SiteService.DefaultSunAvoidance, double? SunAltitude = null, bool SunProtection = true,
    double SettleSeconds = SiteService.DefaultSettleSeconds);

/// <summary>
/// Remembers observing sites and tells the mount where it is and what time it is: on every mount connect
/// and whenever the active site changes. The mount needs both for alt/az, the meridian and parking.
/// </summary>
public sealed class SiteService
{
    private sealed record Settings(
        string? Active = null, List<Site>? Sites = null, double? SunAvoidance = null, bool? SunProtectionOff = null, double? SettleSeconds = null);

    /// <summary>
    /// How long the mount is left after a GoTo before NOVA exposes, solves or moves on (seconds): even a quick mount
    /// rings for a moment after a long slew, which trails the stars in a short solve frame.
    /// </summary>
    public const double DefaultSettleSeconds = 3;

    /// <summary>The settle time until the user sets one; the tests set it to 0 so their slews don't wait.</summary>
    public static double InitialSettleSeconds { get; set; } = DefaultSettleSeconds;

    public double SettleSeconds
    {
        get
        {
            lock (_sync) return _settings.SettleSeconds ?? InitialSettleSeconds;
        }
    }

    public Task SetSettleSecondsAsync(double seconds, CancellationToken ct)
    {
        if (seconds is < 0 or > 60 || double.IsNaN(seconds)) throw new ArgumentException("Settle time must be between 0 and 60 seconds");
        lock (_sync) _settings = _settings with { SettleSeconds = seconds };
        Save();
        _log.Info(seconds == 0 ? "No settling after slews" : $"The mount settles {seconds:0.#} s after each slew");
        return Task.CompletedTask;
    }

    /// <summary>How far from the Sun the telescope stays by default (degrees).</summary>
    public const double DefaultSunAvoidance = 30;

    /// <summary>
    /// The protection used until the user sets one: <see cref="DefaultSunAvoidance"/>. Only the tests change it
    /// (to 0), since where the Sun is depends on when they run.
    /// </summary>
    public static double InitialSunAvoidance { get; set; } = DefaultSunAvoidance;

    /// <summary>The Sun counts as "up" (dangerous) from this altitude: a little below the horizon, to be safe.</summary>
    public const double SunUpAltitude = -3;

    private readonly EquipmentService _equipment;
    private readonly ActivityLog _log;
    private readonly string _file;
    private readonly object _sync = new();
    private Settings _settings;
    private string? _appliedTo; // mount whose current connection already has the site

    public SiteService(EquipmentService equipment, IOptions<NovaOptions> options, ActivityLog log)
    {
        _equipment = equipment;
        _log = log;
        _file = Path.Combine(options.Value.ResolveConfigDirectory(), "sites.json");
        _settings = Load();
        equipment.DevicesChanged += (_, _) => ApplyOnNewConnection();
        _clockWatch = new Timer(_ => _ = WatchMountAsync(), null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(15));
        _sunWatch = new Timer(_ => _ = HaltIfHeadingIntoSunAsync(), null, TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(100));
    }

    private readonly Timer _sunWatch;
    private (double Distance, DateTime Utc)? _lastMovingSunDistance;
    private int _halting;

    /// <summary>
    /// The backstop for every movement, whoever started it (NOVA, the hand controller, another program): while
    /// the mount moves, if it's inside the Sun zone and getting closer to the Sun, abort. It stops near the zone's
    /// edge, far from the Sun itself; moving out of the zone is left alone.
    /// </summary>
    private async Task HaltIfHeadingIntoSunAsync()
    {
        if (_equipment.Mount is not { IsConnected: true } mount || mount.State is not (MountState.Slewing or MountState.Parking))
        {
            _lastMovingSunDistance = null;
            return;
        }
        var limit = SunAvoidance;
        if (limit <= 0 || SunAltitude is { } up && up < SunUpAltitude) return;
        var now = DateTime.UtcNow;
        var distance = Precession.Separation(mount.Coordinates, SolarSystem.Sun(now));
        // How fast it's closing on the Sun, to stop early enough that braking (and the next check) stays outside.
        var closing = _lastMovingSunDistance is { } last && now > last.Utc
            ? (last.Distance - distance) / (now - last.Utc).TotalSeconds
            : 0;
        _lastMovingSunDistance = (distance, now);
        if (closing <= 0.05 || distance - closing * 0.5 >= limit || Interlocked.Exchange(ref _halting, 1) == 1) return;
        try
        {
            _equipment.CancelMountOperation();
            await mount.AbortAsync(CancellationToken.None);
            _log.Warn($"Stopped {mount.Name}: it was slewing towards the Sun ({distance:0}° away; Sun protection keeps it {limit:0}° away). " +
                      "Move it away from the Sun before going on.");
        }
        catch (Exception ex)
        {
            _log.Error($"Couldn't stop {mount.Name} heading towards the Sun", ex);
        }
        finally
        {
            _lastMovingSunDistance = null;
            Interlocked.Exchange(ref _halting, 0);
        }
    }

    /// <summary>Whether a straight move from where the mount points to a JNow position stays clear of the Sun zone.</summary>
    public bool PathIsClear(IMount mount, EquatorialCoordinates targetJNow)
    {
        var limit = SunAvoidance;
        if (limit <= 0 || KnownSite() is not { } site || SunAltitude is { } up && up < SunUpAltitude) return true;
        var now = DateTime.UtcNow;
        return SunSafeRoute.DirectIsSafe(SunSafeRoute.At(mount.Coordinates, now, site), SunSafeRoute.At(targetJNow, now, site),
            SunSafeRoute.At(SolarSystem.Sun(now), now, site), limit);
    }

    /// <summary>
    /// Wraps a slew made by hand (the page's Slew, a GoTo from Stellarium): set at startup to the guider's
    /// <see cref="GuiderService.AroundSlewAsync"/>, so guiding stops for it and starts again afterwards.
    /// </summary>
    public Func<Func<CancellationToken, Task>, CancellationToken, Task>? AroundSlew { get; set; }

    /// <summary><see cref="SlewSafelyAsync"/> for a slew asked for by hand: guiding, when on, stops for it and resumes.</summary>
    public Task ManualSlewAsync(IMount mount, EquatorialCoordinates targetJNow, CancellationToken ct) =>
        AroundSlew is { } around ? around(c => SlewSafelyAsync(mount, targetJNow, c), ct) : SlewSafelyAsync(mount, targetJNow, ct);

    /// <summary>
    /// A GoTo that keeps clear of the Sun on the way, not just at the end: when the direct path could pass
    /// through the Sun zone, it goes round by the pole (see <see cref="SunSafeRoute"/>). Every GoTo NOVA makes
    /// goes through here. The target itself must already have been checked (<see cref="EnsureAwayFromSun"/>).
    /// </summary>
    public async Task SlewSafelyAsync(IMount mount, EquatorialCoordinates targetJNow, CancellationToken ct)
    {
        await SlewAroundTheSunAsync(mount, targetJNow, ct);
        // Drivers report a slew done when they next poll the mount (about once a second), which can be before it has
        // stopped: wait until its position holds still, then let it settle. Everything that follows a GoTo (a solve
        // frame, the next target's first frame) wants it still, or the stars streak.
        if (SettleSeconds <= 0) return; // settling switched off: no waiting at all
        await WaitUntilStillAsync(mount, ct);
        await Task.Delay(TimeSpan.FromSeconds(SettleSeconds), ct);
    }

    /// <summary>How long the reported position must hold still to count as stopped (it updates about once a second).</summary>
    private static readonly TimeSpan StillFor = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// Waits until the mount's reported position stops changing (a tracking mount keeps its RA and Dec): moved less
    /// than 5″ over <see cref="StillFor"/>. Gives up after 15 s with a warning, as some mounts report a wandering position.
    /// </summary>
    private async Task WaitUntilStillAsync(IMount mount, CancellationToken ct)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var (since, at) = (mount.Coordinates, clock.Elapsed);
        while (clock.Elapsed < TimeSpan.FromSeconds(15))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), ct);
            var now = mount.Coordinates;
            if (Precession.Separation(since, now) > 5 / 3600.0) (since, at) = (now, clock.Elapsed);
            else if (clock.Elapsed - at >= StillFor) return;
        }
        _log.Warn($"{mount.Name} still seemed to be moving 15 s after its slew finished: carrying on");
    }

    private async Task SlewAroundTheSunAsync(IMount mount, EquatorialCoordinates targetJNow, CancellationToken ct)
    {
        var limit = SunAvoidance;
        var site = KnownSite();
        if (limit <= 0 || site is null || SunAltitude is { } up && up < SunUpAltitude)
        {
            await SlewResendingSiteAsync(mount, targetJNow, ct);
            return;
        }
        var now = DateTime.UtcNow;
        var route = SunSafeRoute.Plan(SunSafeRoute.At(mount.Coordinates, now, site), SunSafeRoute.At(targetJNow, now, site),
            SunSafeRoute.At(SolarSystem.Sun(now), now, site), limit, site.Latitude)
            ?? throw new InvalidOperationException(
                $"Every way {mount.Name} could slew there passes within {limit:0}° of the Sun. Move it by hand to the far side of the pole first, " +
                "or wait until the Sun has moved on.");
        if (route.Count > 1)
            _log.Info($"{mount.Name}: going round the Sun (by Dec {route[0].DecDegrees:+0;-0}°) to keep {limit:0}° from it");
        for (var i = 0; i < route.Count - 1; i++)
            await SlewResendingSiteAsync(mount, SunSafeRoute.ToJNow(route[i], DateTime.UtcNow, site), ct);
        await SlewResendingSiteAsync(mount, targetJNow, ct);
    }

    /// <summary>
    /// A GoTo that, if the mount refuses it, sends the site and time once more and tries again. ZWO mounts forget
    /// that they've been told where they are when powered off, while their driver still shows the stored location,
    /// and refuse every GoTo until it's set again.
    /// </summary>
    private async Task SlewResendingSiteAsync(IMount mount, EquatorialCoordinates targetJNow, CancellationToken ct)
    {
        // Parked: no use resending the site, the mount has to be unparked.
        if (mount.State == MountState.Parked) throw new InvalidOperationException($"{mount.Name} is parked: unpark it first");
        try
        {
            await mount.SlewAsync(targetJNow, ct);
        }
        catch (InvalidOperationException) when (!ct.IsCancellationRequested && mount.State != MountState.Parked && SiteToSend(mount) is { } where)
        {
            _log.Info($"{mount.Name} refused the GoTo: sending it the site and time again, then trying once more");
            await mount.SetSiteAsync(where, DateTimeOffset.Now, ct);
            lock (_sync) _locationSentUtc = DateTime.UtcNow;
            await Task.Delay(TimeSpan.FromSeconds(1), ct);
            await mount.SlewAsync(targetJNow, ct);
        }
    }

    /// <summary>The location to give the mount: NOVA's active site, else whatever the mount remembers.</summary>
    private GeoLocation? SiteToSend(IMount mount) =>
        ActiveSite?.Location ?? (mount.Location is { } m && (m.Latitude != 0 || m.Longitude != 0) ? m : null);

    private async Task WatchMountAsync()
    {
        await CheckClockAsync();
        await EnsureMountLocationAsync();
        WarnIfPointingNearSun();
    }

    /// <summary>The distance in force: the chosen degrees, or 0 while Sun protection is switched off.</summary>
    public double SunAvoidance
    {
        get
        {
            lock (_sync) return _settings.SunProtectionOff == true ? 0 : _settings.SunAvoidance ?? InitialSunAvoidance;
        }
    }

    public bool SunProtection
    {
        get
        {
            lock (_sync) return _settings.SunProtectionOff != true;
        }
    }

    /// <summary>Switches Sun protection on or off, keeping its distance.</summary>
    public Task SetSunProtectionAsync(bool on, CancellationToken ct)
    {
        lock (_sync) _settings = _settings with { SunProtectionOff = on ? null : true };
        Save();
        if (on) _log.Info($"Sun protection on: the telescope stays {SunAvoidance:0}° from the Sun while it's up");
        else _log.Warn("Sun protection is OFF: NOVA will point the telescope anywhere, even at the Sun. Turn it back on before using the scope outdoors.");
        return Task.CompletedTask;
    }

    public Task SetSunAvoidanceAsync(double degrees, CancellationToken ct)
    {
        if (degrees is < 0 or > 90 || double.IsNaN(degrees)) throw new ArgumentException("Sun protection must be between 0 (off) and 90 degrees");
        lock (_sync) _settings = _settings with { SunAvoidance = degrees };
        Save();
        if (degrees == 0) _log.Warn("Sun protection is OFF: NOVA will point the telescope anywhere, even at the Sun");
        else _log.Info($"Sun protection: the telescope stays {degrees:0}° from the Sun while it's up");
        return Task.CompletedTask;
    }

    private GeoLocation? KnownSite() =>
        ActiveSite?.Location ?? (_equipment.Mount?.Location is { } m && (m.Latitude != 0 || m.Longitude != 0) ? m : null);

    /// <summary>The Sun's altitude now, or null without a site.</summary>
    public double? SunAltitude => KnownSite() is { } site ? Night.SunAltitude(DateTime.UtcNow, site) : null;

    /// <summary>
    /// Why the telescope mustn't point at this J2000 position now (too close to the Sun while it's up), or null.
    /// Without a site NOVA can't tell whether the Sun is up, so it assumes it is.
    /// </summary>
    public string? NearSun(EquatorialCoordinates j2000, string what = "The target")
    {
        var limit = SunAvoidance;
        if (limit <= 0) return null;
        var now = DateTime.UtcNow;
        var sunAltitude = SunAltitude;
        if (sunAltitude is { } up && up < SunUpAltitude) return null;
        var sun = Precession.JNowToJ2000(SolarSystem.Sun(now), now);
        var distance = Precession.Separation(j2000, sun);
        return distance < limit
            ? $"{what} is only {distance:0}° from the Sun{(sunAltitude is null ? " (and without a site NOVA can't tell if it's up)" : "")}: " +
              $"Sun protection keeps the telescope {limit:0}° away while the Sun is up. Pointing at the Sun can blind you and destroy the camera."
            : null;
    }

    /// <summary>Throws if <see cref="NearSun"/> says no.</summary>
    public void EnsureAwayFromSun(EquatorialCoordinates j2000, string what = "The target")
    {
        if (NearSun(j2000, what) is { } problem) throw new InvalidOperationException(problem);
    }

    private DateTime _sunWarnedUtc = DateTime.MinValue;

    // Pointing near the Sun anyway (moved there by hand, a slew from elsewhere, or the Sun rising onto it): say so.
    private void WarnIfPointingNearSun()
    {
        if (_equipment.Mount is not { IsConnected: true } mount || mount.State == MountState.Parked) return;
        var j2000 = Precession.JNowToJ2000(mount.Coordinates, DateTime.UtcNow);
        if (NearSun(j2000, $"{mount.Name} is pointing at a spot that") is not { } problem) return;
        if (DateTime.UtcNow - _sunWarnedUtc < TimeSpan.FromMinutes(5)) return;
        _sunWarnedUtc = DateTime.UtcNow;
        _log.Warn($"{problem} Move it away or park it.");
    }

    private DateTime _locationSentUtc = DateTime.MinValue;
    private int _locationResends;

    /// <summary>
    /// Makes sure the mount has the active site's location, sending it again if the driver shows anything else.
    /// ZWO's driver, for one, reads the mount's own (empty) location while it finishes connecting and overwrites
    /// what NOVA sent; GoTos (and polar alignment) then fail until the location is set again. Called every 15 s,
    /// shortly after connecting, and before slews.
    /// </summary>
    public async Task EnsureMountLocationAsync(CancellationToken ct = default)
    {
        if (_equipment.Mount is not { IsConnected: true } mount || ActiveSite is not { } site) return;
        if (mount.Location is { } where && where.IsNear(site.Location, 0.01))
        {
            _locationResends = 0;
            return;
        }
        lock (_sync)
        {
            // Not more than every 5 s (a driver may take a moment to show the new values).
            if (DateTime.UtcNow - _locationSentUtc < TimeSpan.FromSeconds(5)) return;
            _locationSentUtc = DateTime.UtcNow;
        }
        // Sites are named, never located, in the log: it's on screen (and in screenshots).
        var was = mount.Location is null ? "none" : "a different one";
        try
        {
            await mount.SetSiteAsync(site.Location, DateTimeOffset.Now, ct);
            // Said a few times; a driver that never takes it would otherwise fill the log.
            if (++_locationResends <= 3)
                _log.Info($"{mount.Name} had location {was}: sent site '{site.Name}' again");
            else if (_locationResends == 4)
                _log.Warn($"{mount.Name} keeps showing location {was} instead of '{site.Name}': check its driver settings (NOVA keeps sending it)");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Warn($"Couldn't send the site to {mount.Name}: {ex.Message}");
        }
    }

    private readonly Timer _clockWatch;
    private DateTime? _lastClockReading;

    /// <summary>
    /// Why a GoTo to this J2000 target can't work right now (it's below the horizon), or null. Uses the mount's
    /// own location if it reports one, else the active site; with neither, there's nothing to check against.
    /// </summary>
    public string? BelowHorizon(EquatorialCoordinates j2000, string what = "The target")
    {
        if ((_equipment.Mount?.Location ?? ActiveSite?.Location) is not { } site) return null;
        var altitude = Horizon.Altitude(j2000, DateTime.UtcNow, site);
        return altitude < 0
            ? $"{what} is below the horizon right now ({altitude:0}° altitude), so the mount can't go there. Pick something higher up."
            : null;
    }

    public Site? ActiveSite
    {
        get
        {
            lock (_sync) return _settings.Sites?.FirstOrDefault(s => s.Name == _settings.Active);
        }
    }

    public SiteStatus Status
    {
        get
        {
            Settings settings;
            lock (_sync) settings = _settings;
            var mountLocation = _equipment.Mount is { IsConnected: true } mount ? mount.Location : null;
            var active = ActiveSite;
            return new SiteStatus(
                settings.Sites?.ToList() ?? [],
                settings.Active,
                mountLocation,
                active is not null && mountLocation is not null && !mountLocation.IsNear(active.Location),
                DateTime.UtcNow,
                settings.SunAvoidance ?? InitialSunAvoidance,
                SunAltitude is { } sunUp ? Math.Round(sunUp, 1) : null,
                settings.SunProtectionOff != true,
                settings.SettleSeconds ?? InitialSettleSeconds);
        }
    }

    /// <summary>Adds or updates a site (renaming it if <paramref name="originalName"/> differs) and makes it active.</summary>
    public async Task SaveAsync(Site site, string? originalName, CancellationToken ct)
    {
        var name = site.Name.Trim();
        if (name.Length is 0 or > 60) throw new ArgumentException("Give the site a name (up to 60 characters)");
        if (site.Latitude is < -90 or > 90) throw new ArgumentException("Latitude must be between -90 and 90");
        if (site.Longitude is < -180 or > 180) throw new ArgumentException("Longitude must be between -180 and 180");
        if (site.Elevation is < -500 or > 10_000) throw new ArgumentException("Elevation must be between -500 and 10000 m");
        site = site with { Name = name };

        lock (_sync)
        {
            var sites = _settings.Sites?.ToList() ?? [];
            var replacing = originalName ?? name;
            if (sites.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
                            && !s.Name.Equals(replacing, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException($"There's already a site called '{name}'");
            var index = sites.FindIndex(s => s.Name.Equals(replacing, StringComparison.OrdinalIgnoreCase));
            // Editing the name or coordinates keeps the site's horizon and labels (set on their own, in Horizon…).
            if (index >= 0) sites[index] = site with
            {
                Horizon = site.Horizon ?? sites[index].Horizon,
                HorizonMargin = site.Horizon is null ? sites[index].HorizonMargin : site.HorizonMargin,
                HorizonLabels = site.HorizonLabels ?? sites[index].HorizonLabels,
            };
            else sites.Add(site);
            _settings = _settings with { Active = name, Sites = sites };
        }
        Save();
        _log.Info($"Site '{name}' saved");
        await ApplyNowAsync(ct);
    }

    /// <summary>
    /// Sets a site's own horizon (no points for a level one), the margin kept clear above it, and the labels round its
    /// sky (null leaves them as they are).
    /// </summary>
    public Task SetHorizonAsync(string name, IEnumerable<HorizonPoint> points, double margin, CancellationToken ct,
        IEnumerable<HorizonLabel>? labels = null)
    {
        if (margin is < 0 or > LocalHorizon.MaxMargin || double.IsNaN(margin))
            throw new ArgumentException($"The margin must be between 0 and {LocalHorizon.MaxMargin:0} degrees");
        var tidy = LocalHorizon.Normalize(points);
        var tidyLabels = labels is null ? null : LocalHorizon.NormalizeLabels(labels);
        lock (_sync)
        {
            var sites = _settings.Sites?.ToList() ?? [];
            var index = sites.FindIndex(s => s.Name == name);
            if (index < 0) throw new ArgumentException($"No site called '{name}'");
            sites[index] = sites[index] with
            {
                Horizon = tidy.Count > 0 ? tidy : null,
                HorizonMargin = Math.Round(margin, 1),
                HorizonLabels = tidyLabels is null ? sites[index].HorizonLabels : tidyLabels.Count > 0 ? tidyLabels : null,
            };
            _settings = _settings with { Sites = sites };
        }
        Save();
        _log.Info(tidy.Count > 0
            ? $"Site '{name}' has its own horizon: {tidy.Count} point{(tidy.Count == 1 ? "" : "s")}{(margin > 0 ? $", kept {margin:0.#}° clear" : "")}"
            : $"Site '{name}' has a level horizon");
        if (tidyLabels is { Count: > 0 })
            _log.Info($"Site '{name}' has {tidyLabels.Count} horizon label{(tidyLabels.Count == 1 ? "" : "s")}: {string.Join(", ", tidyLabels.Select(l => l.Text))}");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Where the telescope points now, as an azimuth and altitude at the active site (for a horizon point), or why it
    /// can't say.
    /// </summary>
    public (HorizonPoint? Point, string? Problem) ScopeDirection()
    {
        if (_equipment.Mount is not { IsConnected: true } mount) return (null, "Connect the mount first");
        if ((mount.Location ?? ActiveSite?.Location) is not { } site) return (null, "Set the site first");
        var (altitude, azimuth) = Horizon.AltAz(Horizon.ToVector(mount.Coordinates, DateTime.UtcNow, site));
        return (new HorizonPoint(Math.Round(azimuth, 1), Math.Round(altitude, 1)), null);
    }

    public async Task SelectAsync(string name, CancellationToken ct)
    {
        lock (_sync)
        {
            if (_settings.Sites?.Any(s => s.Name == name) != true) throw new ArgumentException($"No site called '{name}'");
            _settings = _settings with { Active = name };
        }
        Save();
        _log.Info($"Using site '{name}'");
        await ApplyNowAsync(ct);
    }

    public Task DeleteAsync(string name, CancellationToken ct)
    {
        lock (_sync)
        {
            var sites = _settings.Sites?.ToList() ?? [];
            if (sites.RemoveAll(s => s.Name == name) == 0) throw new ArgumentException($"No site called '{name}'");
            var active = _settings.Active == name ? sites.FirstOrDefault()?.Name : _settings.Active;
            _settings = _settings with { Active = active, Sites = sites };
        }
        Save();
        _log.Info($"Deleted site '{name}'");
        return ApplyNowAsync(ct);
    }

    public static string Describe(GeoLocation l) =>
        $"{Math.Abs(l.Latitude):0.0000}°{(l.Latitude >= 0 ? "N" : "S")} {Math.Abs(l.Longitude):0.0000}°{(l.Longitude >= 0 ? "E" : "W")}, {l.Elevation:0} m";

    private Task ApplyNowAsync(CancellationToken ct)
    {
        lock (_sync) _appliedTo = null;
        return _equipment.Mount is { IsConnected: true } mount ? ApplyAsync(mount, ct) : Task.CompletedTask;
    }

    /// <summary>
    /// Every so often: if the mount reports a clock reading that's more than a couple of minutes off (it
    /// restarted, or never got the time), set it. Only new readings count — some drivers report the time once
    /// and leave the value as it was, which would otherwise look ever more wrong as time passes.
    /// </summary>
    public async Task CheckClockAsync()
    {
        if (_equipment.Mount is not { IsConnected: true } mount || mount.ClockUtc is not { } clock) return;
        lock (_sync)
        {
            if (clock == _lastClockReading) return;
            _lastClockReading = clock;
        }
        var off = clock - DateTime.UtcNow;
        if (Math.Abs(off.TotalMinutes) < 2) return;
        try
        {
            // A clock that's far out means the mount was powered off: it has forgotten its location too (even if
            // the driver still shows it), so send both.
            if (SiteToSend(mount) is { } where)
            {
                await mount.SetSiteAsync(where, DateTimeOffset.Now, CancellationToken.None);
                lock (_sync) _locationSentUtc = DateTime.UtcNow;
                _log.Warn($"{mount.Name}'s clock said {clock:yyyy-MM-dd HH:mm} UTC ({Describe(off)} off), so it was powered off: time and location sent again");
            }
            else
            {
                await mount.SetClockAsync(DateTimeOffset.Now, CancellationToken.None);
                _log.Warn($"{mount.Name}'s clock said {clock:yyyy-MM-dd HH:mm} UTC ({Describe(off)} off): set it to the right time");
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"{mount.Name}'s clock is {Describe(off)} off and couldn't be set: {ex.Message}");
        }
    }

    private static string Describe(TimeSpan off)
    {
        var span = off.Duration();
        return span.TotalDays >= 365 ? $"{span.TotalDays / 365.25:0} years"
            : span.TotalDays >= 1 ? $"{span.TotalDays:0} days"
            : span.TotalHours >= 1 ? $"{span.TotalHours:0.#} hours"
            : $"{span.TotalMinutes:0} minutes";
    }

    private void ApplyOnNewConnection()
    {
        var mount = _equipment.Mount;
        lock (_sync)
        {
            if (mount is not { IsConnected: true })
            {
                _appliedTo = null; // send again on the next connect
                return;
            }
            if (_appliedTo == mount.Name) return;
            _appliedTo = mount.Name;
        }
        _ = ApplyAsync(mount, CancellationToken.None);
    }

    private async Task ApplyAsync(IMount mount, CancellationToken ct)
    {
        if (ActiveSite is not { } site)
        {
            // No site chosen in NOVA. The time still matters, and if the driver remembers a location, send that
            // back too: mounts like ZWO's forget both at power-on and won't move until they have them, even though
            // the driver still shows the old location.
            try
            {
                if (mount.Location is { } remembered && (remembered.Latitude != 0 || remembered.Longitude != 0))
                {
                    await mount.SetSiteAsync(remembered, DateTimeOffset.Now, ct);
                    _log.Info($"{mount.Name}: time and its remembered location sent. Set your site in NOVA's Mount panel to be sure it's right.");
                }
                else
                {
                    await mount.SetClockAsync(DateTimeOffset.Now, ct);
                    _log.Warn($"{mount.Name}: time sent, but no location: set your site in NOVA's Mount panel (the mount won't GoTo without it)");
                }
                lock (_sync) _appliedTo = mount.Name;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lock (_sync) _appliedTo = null;
                _log.Warn($"Couldn't set {mount.Name}'s clock: {ex.Message}");
            }
            return;
        }
        try
        {
            await mount.SetSiteAsync(site.Location, DateTimeOffset.Now, ct);
            lock (_sync)
            {
                _appliedTo = mount.Name;
                _locationSentUtc = DateTime.UtcNow;
            }
            _log.Info($"{mount.Name}: site '{site.Name}' and time sent");
            // The driver may still be starting up and overwrite it: check again shortly.
            foreach (var wait in new[] { 6, 15 })
            {
                await Task.Delay(TimeSpan.FromSeconds(wait), ct);
                await EnsureMountLocationAsync(ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            lock (_sync) _appliedTo = null;
            _log.Warn($"Couldn't send the site to {mount.Name}: {ex.Message}");
        }
    }

    private Settings Load()
    {
        try
        {
            if (File.Exists(_file)) return JsonSerializer.Deserialize<Settings>(File.ReadAllText(_file)) ?? new();
        }
        catch (Exception ex)
        {
            _log.Warn($"Ignoring unreadable {_file}: {ex.Message}");
        }
        return new Settings();
    }

    private void Save()
    {
        try
        {
            Settings snapshot;
            lock (_sync) snapshot = _settings;
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            }));
        }
        catch (Exception ex)
        {
            _log.Error($"Could not save {_file}", ex);
        }
    }
}
