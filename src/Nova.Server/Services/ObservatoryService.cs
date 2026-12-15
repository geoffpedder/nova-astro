using Nova.Core.Equipment;

namespace Nova.Server.Services;

/// <summary>
/// The observatory around the telescope: its roof and its weather station. Keeps the one rule that matters most, that
/// the roof never closes on a telescope that isn't parked (and the mount isn't unparked under a closed roof), and
/// watches the weather: every change is logged, and turning unsafe raises <see cref="TurnedUnsafe"/> at once, so a
/// sequence can stop its frame. Closing up for the weather is the sequence's job; outside one, NOVA says so and
/// leaves the roof to you.
/// </summary>
public sealed class ObservatoryService : IDisposable
{
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(1);

    private readonly EquipmentService _equipment;
    private readonly ActivityLog _log;
    private readonly Timer _timer;
    private WeatherSafety _lastSafety = WeatherSafety.Unknown;
    private RoofState _lastRoof = RoofState.Unknown;
    private string? _lastWeatherName, _lastRoofName;
    private int _checking;
    private int _novaMoving; // NOVA is moving the roof, and logs it itself

    public ObservatoryService(EquipmentService equipment, ActivityLog log)
    {
        (_equipment, _log) = (equipment, log);
        _timer = new Timer(_ => Check(), null, CheckEvery, CheckEvery);
    }

    public NotificationService? Notifications { get; set; }

    /// <summary>Whether a sequence is running, and so closes up for the weather itself.</summary>
    public Func<bool>? SequenceRunning { get; set; }

    /// <summary>Raised (from a timer thread) when the weather station turns unsafe.</summary>
    public event EventHandler? TurnedUnsafe;

    public IRoof? Roof => _equipment.Roof is { IsConnected: true } roof ? roof : null;
    public IWeather? Weather => _equipment.Weather is { IsConnected: true } weather ? weather : null;

    /// <summary>The weather station says it's unsafe. Unknown (no reading yet, or no station) isn't.</summary>
    public bool Unsafe => Weather?.Safety == WeatherSafety.Unsafe;

    /// <summary>What the weather station is unhappy about ("Precip (mm) 2"), for the log and notifications.</summary>
    public string WhyUnsafe()
    {
        if (Weather is not { } weather) return "no weather station";
        var bad = weather.Readings.Where(r => r.State == WeatherSafety.Unsafe).ToList();
        if (bad.Count == 0) bad = weather.Readings.Where(r => r.State == WeatherSafety.Warning).ToList();
        return bad.Count == 0
            ? $"{weather.Name} says it's unsafe"
            : string.Join(", ", bad.Select(r => $"{r.Label} {r.Value:0.#}"));
    }

    /// <summary>Why the mount can't be unparked now (the roof isn't open), or null when it can.</summary>
    public string? UnparkBlocked() =>
        Roof is { } roof && roof.State != RoofState.Open
            ? $"{roof.Name} is {Describe(roof.State)}: open it before unparking the mount"
            : null;

    /// <summary>Why the roof can't close now (the mount isn't known to be parked), or null when it can.</summary>
    public string? CloseBlocked()
    {
        if (_equipment.Mount is not { IsConnected: true } mount)
            return "Connect the mount first, so NOVA can check it's parked before closing the roof";
        return mount.State == MountState.Parked ? null : $"Park {mount.Name} before closing the roof";
    }

    public async Task OpenRoofAsync(CancellationToken ct)
    {
        if (Roof is not { } roof) throw new InvalidOperationException("No roof connected");
        if (roof.State == RoofState.Open) return;
        if (Unsafe) _log.Warn($"Opening {roof.Name} although the weather is unsafe ({WhyUnsafe()})");
        else _log.Info($"Opening {roof.Name}");
        await MovingAsync(roof, roof.OpenAsync(ct));
        _log.Info($"{roof.Name} is open");
    }

    public async Task CloseRoofAsync(CancellationToken ct)
    {
        if (Roof is not { } roof) throw new InvalidOperationException("No roof connected");
        if (roof.State == RoofState.Closed) return;
        if (CloseBlocked() is { } why) throw new InvalidOperationException(why);
        _log.Info($"Closing {roof.Name}");
        await MovingAsync(roof, roof.CloseAsync(ct));
        _log.Info($"{roof.Name} is closed");
    }

    /// <summary>A move NOVA logs itself: not logged again by <see cref="Check"/> as a change seen from outside.</summary>
    private async Task MovingAsync(IRoof roof, Task move)
    {
        Interlocked.Increment(ref _novaMoving);
        try
        {
            await move;
        }
        finally
        {
            (_lastRoofName, _lastRoof) = (roof.Name, roof.State);
            Interlocked.Decrement(ref _novaMoving);
        }
    }

    /// <summary>Logs roof and weather changes, and raises <see cref="TurnedUnsafe"/>.</summary>
    public void Check()
    {
        if (Interlocked.Exchange(ref _checking, 1) == 1) return;
        try
        {
            var weather = Weather;
            var safety = weather?.Safety ?? WeatherSafety.Unknown;
            if (weather?.Name != _lastWeatherName) (_lastWeatherName, _lastSafety) = (weather?.Name, WeatherSafety.Unknown);
            if (weather is not null && safety != _lastSafety)
            {
                var was = _lastSafety;
                _lastSafety = safety;
                switch (safety)
                {
                    case WeatherSafety.Unsafe:
                        _log.Warn($"Weather unsafe: {WhyUnsafe()}");
                        TurnedUnsafe?.Invoke(this, EventArgs.Empty);
                        if (SequenceRunning?.Invoke() != true && Roof is { State: not RoofState.Closed } roof)
                            Notifications?.Notify(NotificationKind.NeedsYou, "Weather unsafe",
                                $"{WhyUnsafe()}. {roof.Name} is {Describe(roof.State)}, and NOVA only closes it itself during a sequence.");
                        break;
                    case WeatherSafety.Warning:
                        _log.Warn($"Weather warning: {WhyUnsafe()}");
                        break;
                    case WeatherSafety.Safe when was != WeatherSafety.Unknown:
                        _log.Info("Weather safe again");
                        break;
                }
            }

            var roofNow = Roof;
            if (roofNow?.Name != _lastRoofName) (_lastRoofName, _lastRoof) = (roofNow?.Name, roofNow?.State ?? RoofState.Unknown);
            else if (roofNow is not null && roofNow.State != _lastRoof && Volatile.Read(ref _novaMoving) == 0)
            {
                _lastRoof = roofNow.State;
                var line = $"{roofNow.Name}: {Describe(roofNow.State)}";
                if (roofNow.State == RoofState.Error) _log.Warn(line); else _log.Info(line);
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"Checking the roof and weather: {ex.Message}");
        }
        finally
        {
            Volatile.Write(ref _checking, 0);
        }
    }

    public static string Describe(RoofState state) => state switch
    {
        RoofState.Open => "open",
        RoofState.Closed => "closed",
        RoofState.Opening => "opening",
        RoofState.Closing => "closing",
        RoofState.Error => "reporting an error",
        _ => "neither open nor closed",
    };

    public void Dispose() => _timer.Dispose();
}
