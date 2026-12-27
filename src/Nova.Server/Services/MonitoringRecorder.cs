using System.Threading.Channels;
using Nova.Core.Astronomy;
using Nova.Core.Equipment;
using Nova.Core.Guiding;

namespace Nova.Server.Services;

/// <summary>
/// What the Monitoring tab's history needs of a moment, taken from the status NOVA sends the browsers every second.
/// </summary>
/// <param name="Connected">Whether the equipment is connected: no readings are taken while it isn't.</param>
/// <param name="StepsSinceDither">Guide steps since the last dither in the guide graph; null with none in it.</param>
public sealed record Observation(
    DateTime Utc, bool Connected, IReadOnlyDictionary<string, double> Values, IReadOnlyDictionary<string, string> Words,
    GuiderState Guider, int? StepsSinceDither, SequencerStatus? Sequence, AutofocusStatus? Autofocus, IReadOnlyList<LogEntry> Log)
{
    /// <summary>
    /// The guide steps the history's RMS is of: about a minute's worth, so a short spell of bad guiding shows. NOVA's
    /// own figure (the Guider panel's) covers up to 300, which hides one.
    /// </summary>
    private const int GuideSteps = 30;

    /// <summary>The RMS of the last steady steps (not settling), in the graph's units; null with none.</summary>
    public static (double Ra, double Dec, double Total)? GuideRms(IReadOnlyList<GuidePoint> history)
    {
        var steady = history.Where(p => !p.Settling).TakeLast(GuideSteps).ToList();
        if (steady.Count == 0) return null;
        var (ra, dec) = (steady.Average(p => p.Ra * p.Ra), steady.Average(p => p.Dec * p.Dec));
        return (Math.Sqrt(ra), Math.Sqrt(dec), Math.Sqrt(ra + dec));
    }

    public static Observation From(StatusSnapshot now, IReadOnlyList<LogEntry> log, DateTime utc)
    {
        var values = new Dictionary<string, double>();
        var words = new Dictionary<string, string>();
        void Value(string name, double? value, int decimals)
        {
            if (value is { } v && double.IsFinite(v)) values[name] = Math.Round(v, decimals);
        }
        void Word(string name, string? word)
        {
            if (!string.IsNullOrEmpty(word)) words[name] = word;
        }

        var guider = now.Guider;
        if (guider.Connected)
        {
            Word("guider", guider.State.ToString());
            if (guider.State == GuiderState.Guiding)
            {
                // Pixels until the guide camera's scale is known, under names of their own: they'd be nonsense on the
                // same chart as arcseconds.
                var px = guider.Stats.Units == "arcsec" ? "" : "Px";
                if (GuideRms(guider.History) is { } rms)
                {
                    Value("rmsRa" + px, rms.Ra, 3);
                    Value("rmsDec" + px, rms.Dec, 3);
                    Value("rms" + px, rms.Total, 3);
                    // NOVA's own figures, so that looking back shows what the Guider panel said.
                    Value("rmsLong" + px, guider.Stats.RmsTotal, 3);
                    Value("rmsLongRa" + px, guider.Stats.RmsRa, 3);
                    Value("rmsLongDec" + px, guider.Stats.RmsDec, 3);
                }
            }
        }
        if (now.Camera is { Connected: true, Controls.Cooler: { } cooler })
        {
            Value("sensor", cooler.Temperature, 1);
            if (cooler.On) Value("sensorTarget", cooler.TargetTemperature, 1);
            Value("coolerPower", cooler.On ? cooler.PowerPercent : null, 0);
        }
        if (now.Focuser is { Connected: true } focuser)
        {
            Value("focuser", focuser.Position, 0);
            Value("focuserTemp", focuser.Temperature, 1);
        }
        if (now.FilterWheel is { Connected: true } wheel && wheel.Position >= 1 && wheel.Position <= wheel.Names.Count)
            Word("filter", wheel.Names[wheel.Position - 1]); // slots count from 1
        if (now.Mount is { Connected: true } mount)
        {
            Word("mount", mount.State.ToString());
            if (mount.SideOfPier is { } side) Word("pier", side.ToString());
            var site = now.Site.MountLocation ?? now.Site.Sites.FirstOrDefault(s => s.Name == now.Site.Active)?.Location;
            if (site is { } at) Value("altitude", Horizon.Altitude(new EquatorialCoordinates(mount.RaHours, mount.DecDegrees), utc, at), 1);
        }
        if (now.Rotator is { Connected: true } rotator) Value("rotator", rotator.Angle, 1);
        if (now.Roof is { Connected: true } roof) Word("roof", roof.State.ToString());
        if (now.Weather is { Connected: true } weather)
        {
            Word("safety", weather.Safety.ToString());
            foreach (var reading in weather.Readings) Value("w:" + reading.Label, reading.Value, 2);
        }
        if (now.Sequencer is { Running: true, Status: { } sequence })
        {
            Value("framesDone", sequence.FramesDone, 0);
            Value("framesTotal", sequence.FramesTotal, 0);
            Word("sequence", sequence.State);
            Word("target", sequence.Target);
            Word("step", sequence.Step);
        }

        // What was added from the drivers. The text only where the number doesn't say it ("5:35:17", a switch).
        foreach (var (id, value) in now.Monitoring?.Values ?? new Dictionary<string, MonitoringValue>())
        {
            if (value.Number is { } number) values["i:" + id] = number;
            if (value.Number is null || !double.TryParse(value.Text, System.Globalization.CultureInfo.InvariantCulture, out _)) Word("i:" + id, value.Text);
        }

        int? sinceDither = null;
        for (var i = guider.History.Count - 1; i >= 0 && sinceDither is null; i--)
            if (guider.History[i].Dither) sinceDither = guider.History.Count - 1 - i;
        return new Observation(utc, now.EquipmentConnected, values, words, guider.State, sinceDither,
            now.Sequencer.Status, now.Autofocus.Last, log);
    }
}

/// <summary>
/// Remembers how the session goes, for the Monitoring tab: a reading of everything every ten seconds while the equipment
/// is connected, every light frame saved, and what happened (sequences, autofocus runs, flips, dithers, a lost guide
/// star, warnings). It works only from the status NOVA already puts together every second, so it asks nothing of the
/// equipment and nothing that controls it knows it's there.
/// </summary>
public sealed class MonitoringRecorder : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(10);
    /// <summary>The clock was set back by more than this: the history so far is in the wrong time.</summary>
    private static readonly TimeSpan SetBack = TimeSpan.FromMinutes(1);

    // Handed over to a loop of its own, so nothing here ever holds up the status or the camera. Should it fall far
    // behind, the oldest status goes: the next says it all again.
    private readonly Channel<StatusSnapshot> _statuses =
        Channel.CreateBounded<StatusSnapshot>(new BoundedChannelOptions(30) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    private readonly MonitoringHistory _history;
    private readonly ActivityLog _log;
    private readonly SystemStatsService _system;
    private readonly ILogger<MonitoringRecorder> _logger;

    private Observation? _before;
    private DateTime _lastSample = DateTime.MinValue;
    private LogEntry? _lastLog;
    private HistorySequence? _sequence;

    public MonitoringRecorder(MonitoringHistory history, ActivityLog log, SystemStatsService system, ILogger<MonitoringRecorder> logger,
        StatusReporter? status = null, ImagingService? imaging = null)
    {
        (_history, _log, _system, _logger) = (history, log, system, logger);
        if (status is not null) status.Reported += now => _statuses.Writer.TryWrite(now);
        if (imaging is not null) imaging.FrameSaved += Frame;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var now in _statuses.Reader.ReadAllAsync(stoppingToken))
            try
            {
                var seen = Observation.From(now, _log.Recent, DateTime.UtcNow);
                Observe(seen, SampleDue(seen) ? await _system.ReadAsync(stoppingToken) : null);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Recording for the Monitoring tab failed");
            }
    }

    /// <summary>Whether it's time for a reading.</summary>
    private bool SampleDue(Observation now) =>
        // Half a second's grace: the status comes once a second, a few milliseconds early or late.
        now.Connected && (now.Utc - _lastSample >= Every - TimeSpan.FromSeconds(0.5) || WasSetBack(now));

    private bool WasSetBack(Observation now) => _lastSample - now.Utc > SetBack;

    /// <summary>Records what's new since the moment before, and a reading when one is due.</summary>
    public void Observe(Observation now, SystemStats? system = null)
    {
        var due = SampleDue(now);
        if (WasSetBack(now))
        {
            // The times so far would be ahead of everything to come: start again.
            _history.Clear();
            (_before, _sequence, _lastSample) = (null, null, DateTime.MinValue);
        }
        Sequence(now);
        // The equipment going (with a warning about it) is still part of the session.
        if (now.Connected || _before is { Connected: true } || now.Sequence is { FinishedUtc: null })
        {
            Happenings(now);
            Warnings(now);
        }
        else _lastLog = now.Log.Count > 0 ? now.Log[^1] : null;
        if (due)
        {
            _lastSample = now.Utc;
            _history.Sample(Ms(now.Utc), WithSystem(now.Values, system), now.Words);
        }
        _before = now;
    }

    /// <summary>
    /// A light frame that was saved. Darks, flats, bias, and frames only looked at (loops, focusing, solving) are left
    /// out: their stars, or lack of them, say nothing about the night.
    /// </summary>
    public void Frame(SavedFrame frame)
    {
        if (frame.Type is not (null or FrameType.Light)) return;
        var stars = frame.Info.Stars;
        _history.Add(new HistoryFrame(Ms(frame.Info.CapturedUtc), frame.Target, frame.Filter, frame.Info.DurationSeconds,
            stars.MedianHfr is { } hfr && double.IsFinite(hfr) ? Math.Round(hfr, 2) : null, stars.Count));
    }

    /// <summary>The sequence's start, end, pauses and progress.</summary>
    private void Sequence(Observation now)
    {
        if (now.Sequence is not { } status) return;
        var id = Ms(status.StartedUtc);
        var known = _sequence?.Id == id ? _sequence : null;
        if (known is null && _before is null && status.FinishedUtc is not null) return; // over before the history began

        var sequence = new HistorySequence(id, status.SequenceName, status.FinishedUtc is { } end ? Ms(end) : null, status.State,
            status.FramesDone, status.FramesTotal, status.State is "Failed" ? status.Message : null);
        if (sequence == known) return;
        if (known is not null && known.State != sequence.State && sequence.End is null)
            Happened(now.Utc, sequence.State == "Paused" ? "paused" : "resumed", sequence.State == "Paused" ? "Sequence paused" : "Sequence resumed");
        _sequence = sequence;
        _history.Set(sequence);
    }

    private void Happenings(Observation now)
    {
        if (now.Sequence is { Target: { } target } status && status.FinishedUtc is null
            && (_before?.Sequence is not { } last || last.StartedUtc != status.StartedUtc || last.Target != target))
            Happened(now.Utc, "target", target);
        if (_before is not { } before) return;

        if (now.Sequence is { } running && before.Sequence is { } was && was.StartedUtc == running.StartedUtc && running.Flips > was.Flips)
            Happened(now.Utc, "flip", "Meridian flip");
        // Each step moves the last dither one further back in the guide graph: closer than it was is a new one.
        if (now.StepsSinceDither is { } steps && (before.StepsSinceDither is not { } stepsBefore || steps < stepsBefore))
            Happened(now.Utc, "dither", "Dither");
        if (now.Guider == GuiderState.LostLock && before.Guider != GuiderState.LostLock)
            Happened(now.Utc, "lost", "Guide star lost");
        if (now.Autofocus is { Running: false, Succeeded: { } ok } focus
            && (before.Autofocus is not { } earlier || earlier.StartedUtc != focus.StartedUtc || earlier.Running))
            Happened(now.Utc, "autofocus", ok
                ? $"Autofocus: {focus.BestPosition}" + (focus.FinalHfr is { } hfr && double.IsFinite(hfr) ? $", HFR {hfr.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}" : "")
                : $"Autofocus failed: {focus.Message}");
    }

    private void Warnings(Observation now)
    {
        // From the newest back to the last one seen (all of them if it's gone from the log since).
        var news = now.Log.Reverse().TakeWhile(e => !ReferenceEquals(e, _lastLog)).Reverse().ToList();
        foreach (var entry in news.Where(e => e.Level is "warn" or "error"))
            _history.Add(new HistoryEvent(Ms(entry.TimeUtc), entry.Level, entry.Message));
        if (now.Log.Count > 0) _lastLog = now.Log[^1];
    }

    private void Happened(DateTime utc, string kind, string text) =>
        _history.Add(new HistoryEvent(Ms(utc), kind, text));

    private static IReadOnlyDictionary<string, double> WithSystem(IReadOnlyDictionary<string, double> values, SystemStats? system)
    {
        if (system is null) return values;
        var all = new Dictionary<string, double>(values);
        if (system.CpuPercent is { } cpu) all["cpu"] = cpu;
        if (system.CpuTemperature is { } temperature) all["cpuTemp"] = temperature;
        if (system.MemoryUsedBytes is { } used && system.MemoryTotalBytes is > 0 and { } total) all["memory"] = Math.Round(100.0 * used / total, 1);
        // Where frames are going: the USB drive, when there's one, comes after the mini PC's own disk.
        if (system.Disks.Count > 0) all["diskFree"] = Math.Round(system.Disks[^1].FreeBytes / 1e9, 1);
        return all;
    }

    private static long Ms(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
}
