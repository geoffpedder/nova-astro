using System.Globalization;

namespace Nova.Server.Services;

/// <summary>A saved light frame.</summary>
/// <param name="T">When its exposure started, in milliseconds since 1970 (UTC), as all the history's times are.</param>
public sealed record HistoryFrame(
    long T, string? Target, string? Filter, double Seconds, double? Hfr, int Stars);

/// <param name="Kind">autofocus, flip, dither, lost, target, paused, resumed, warn or error.</param>
public sealed record HistoryEvent(long T, string Kind, string Text);

/// <param name="Id">When it started, which is also what tells sequences apart.</param>
/// <param name="End">When it ended; null while it runs.</param>
/// <param name="State">Running, Paused, Done, Failed or Aborted.</param>
public sealed record HistorySequence(
    long Id, string Name, long? End, string State, int FramesDone, int FramesTotal, string? Message = null);

/// <summary>
/// The session's history, or what was added to it since the page last asked. The readings are given as columns, one
/// array per reading with a null where there was none: a fraction of the size of naming every reading every time.
/// </summary>
/// <param name="Cursor">Pass it back to get only what's new.</param>
/// <param name="Whole">This is everything there is (not only what's new): start again with it.</param>
/// <param name="Sequences">Those that began, changed or ended; each replaces the one with the same id.</param>
public sealed record HistoryPart(
    string Cursor, bool Whole, IReadOnlyList<long> Times,
    IReadOnlyDictionary<string, double?[]> Values, IReadOnlyDictionary<string, string?[]> Words,
    IReadOnlyList<HistoryFrame> Frames, IReadOnlyList<HistoryEvent> Events, IReadOnlyList<HistorySequence> Sequences);

/// <summary>
/// What the Monitoring tab's charts show: how things went since NOVA started. Kept in memory only, so it begins empty
/// each time NOVA does, and no longer than two days, so a mini PC that's left on doesn't fill up with it.
/// </summary>
public sealed class MonitoringHistory
{
    private static readonly TimeSpan Longest = TimeSpan.FromHours(48);
    /// <summary>Old readings are dropped a batch at a time: each drop moves all the rest along.</summary>
    private static readonly TimeSpan Batch = TimeSpan.FromMinutes(10);

    private readonly object _sync = new();
    // Tells this run's cursors from those of before a restart (or before the history was started again).
    private string _run = NewRun();
    private readonly List<long> _times = [];
    // A column per reading, each as long as the times: NaN, or null for words, where there was none.
    private readonly Dictionary<string, List<double>> _values = [];
    private readonly Dictionary<string, List<string?>> _words = [];
    private readonly List<HistoryFrame> _frames = [];
    private readonly List<HistoryEvent> _events = [];
    private readonly SortedDictionary<long, (HistorySequence Sequence, long Version)> _sequences = [];
    // How many of each were dropped from the front, so a cursor counts from the start whatever has gone since.
    private long _droppedTimes, _droppedFrames, _droppedEvents;
    private long _version;

    private static string NewRun() => Guid.NewGuid().ToString("N")[..8];

    /// <summary>A reading of everything: what isn't connected isn't in it.</summary>
    /// <param name="values">Numbers by name: "rms", "sensor", "altitude", "cpu"..., "w:" and the label for a weather
    /// station's readings, "i:" and the id for the items added to the tab.</param>
    /// <param name="words">Words by name: "guider", "mount", "target", "safety"...</param>
    public void Sample(long t, IReadOnlyDictionary<string, double> values, IReadOnlyDictionary<string, string> words)
    {
        lock (_sync)
        {
            Drop(t);
            Fill(_values, values, double.NaN);
            Fill(_words, words!, null);
            _times.Add(t);
        }
    }

    private void Fill<T>(Dictionary<string, List<T>> columns, IReadOnlyDictionary<string, T> now, T none)
    {
        foreach (var name in now.Keys)
            if (!columns.ContainsKey(name)) columns[name] = Enumerable.Repeat(none, _times.Count).ToList();
        foreach (var (name, column) in columns)
            column.Add(now.TryGetValue(name, out var value) ? value : none);
    }

    public void Add(HistoryFrame frame)
    {
        lock (_sync) _frames.Add(frame);
    }

    public void Add(HistoryEvent happened)
    {
        lock (_sync) _events.Add(happened);
    }

    /// <summary>A sequence as it is now: replaces what was known of it.</summary>
    public void Set(HistorySequence sequence)
    {
        lock (_sync) _sequences[sequence.Id] = (sequence, ++_version);
    }

    /// <summary>Starts again with nothing.</summary>
    public void Clear()
    {
        lock (_sync)
        {
            _run = NewRun();
            _times.Clear();
            _values.Clear();
            _words.Clear();
            _frames.Clear();
            _events.Clear();
            _sequences.Clear();
            _droppedTimes = _droppedFrames = _droppedEvents = 0;
        }
    }

    /// <param name="cursor">From an earlier answer, to get only what was added since.</param>
    public HistoryPart Get(string? cursor = null)
    {
        lock (_sync)
        {
            var since = Parse(cursor);
            var (times, frames, events, version) = since ?? (_droppedTimes, _droppedFrames, _droppedEvents, 0);
            var from = (int)(times - _droppedTimes);
            var end = string.Join('.', new[] { _droppedTimes + _times.Count, _droppedFrames + _frames.Count, _droppedEvents + _events.Count, _version }
                .Select(n => n.ToString(CultureInfo.InvariantCulture)));
            return new HistoryPart($"{_run}.{end}", since is null, _times[from..],
                Columns(_values, column => Numbers(column, from)), Columns(_words, column => column.Skip(from).ToArray()),
                _frames[(int)(frames - _droppedFrames)..], _events[(int)(events - _droppedEvents)..],
                _sequences.Values.Where(s => s.Version > version).Select(s => s.Sequence).ToList());
        }
    }

    // Only those with something in them: a reading that went away isn't sent as nulls for ever.
    private static Dictionary<string, TOut?[]> Columns<TIn, TOut>(Dictionary<string, List<TIn>> columns, Func<List<TIn>, TOut?[]> part) =>
        columns.Select(c => (c.Key, Part: part(c.Value))).Where(c => c.Part.Any(v => v is not null)).ToDictionary(c => c.Key, c => c.Part);

    private static double?[] Numbers(List<double> column, int from)
    {
        var part = new double?[column.Count - from];
        for (var i = 0; i < part.Length; i++) part[i] = double.IsNaN(column[from + i]) ? null : column[from + i];
        return part;
    }

    /// <summary>What a cursor had already got, or null when it's from another run or before what's still kept.</summary>
    private (long Times, long Frames, long Events, long Version)? Parse(string? cursor)
    {
        if (cursor?.Split('.') is not [var run, .. var counts] || run != _run || counts.Length != 4) return null;
        var n = new long[4];
        for (var i = 0; i < 4; i++)
            if (!long.TryParse(counts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n[i])) return null;
        return n[0] >= _droppedTimes && n[0] <= _droppedTimes + _times.Count
               && n[1] >= _droppedFrames && n[1] <= _droppedFrames + _frames.Count
               && n[2] >= _droppedEvents && n[2] <= _droppedEvents + _events.Count && n[3] <= _version
            ? (n[0], n[1], n[2], n[3])
            : null;
    }

    private void Drop(long now)
    {
        var oldest = now - (long)Longest.TotalMilliseconds;
        if (_times.Count == 0 || _times[0] >= oldest - (long)Batch.TotalMilliseconds) return;
        var gone = _times.FindIndex(t => t >= oldest);
        if (gone < 0) gone = _times.Count;
        _times.RemoveRange(0, gone);
        _droppedTimes += gone;
        foreach (var column in _values.Values) column.RemoveRange(0, gone);
        foreach (var column in _words.Values) column.RemoveRange(0, gone);
        foreach (var name in _values.Where(c => c.Value.TrueForAll(double.IsNaN)).Select(c => c.Key).ToList()) _values.Remove(name);
        foreach (var name in _words.Where(c => c.Value.TrueForAll(w => w is null)).Select(c => c.Key).ToList()) _words.Remove(name);
        _droppedFrames += DropOld(_frames, f => f.T < oldest);
        _droppedEvents += DropOld(_events, e => e.T < oldest);
        foreach (var id in _sequences.Where(s => s.Value.Sequence.End < oldest).Select(s => s.Key).ToList()) _sequences.Remove(id);
    }

    private static int DropOld<T>(List<T> list, Predicate<T> old)
    {
        var kept = list.FindIndex(x => !old(x));
        if (kept < 0) kept = list.Count;
        list.RemoveRange(0, kept);
        return kept;
    }
}
