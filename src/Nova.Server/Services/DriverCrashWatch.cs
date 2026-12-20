using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace Nova.Server.Services;

/// <summary>
/// Watches NOVA's INDI server's log for a driver INDI has given up on: one that crashed over and over until indiserver
/// stopped restarting it ("Driver indi_x: Terminated after #10 restarts."). Its devices are gone then, which otherwise
/// only shows as a camera or mount that isn't there. Says so once in the activity log, and Drivers… marks it.
/// Linux only, with NOVA's own INDI server; needs read access to the service logs (the systemd-journal group, which
/// the install gives NOVA's user).
/// </summary>
public sealed partial class DriverCrashWatch(ActivityLog log, IOptions<NovaOptions> options) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(20);
    /// <summary>How far back to look when NOVA starts: a driver may have given up before NOVA was running.</summary>
    private static readonly TimeSpan Lookback = TimeSpan.FromMinutes(30);

    private readonly object _sync = new();
    private readonly HashSet<string> _crashed = new(StringComparer.Ordinal);

    /// <summary>Reads indiserver's log since a time (replaceable in tests).</summary>
    public Func<DateTimeOffset, CancellationToken, Task<string>> ReadLog { get; set; } = ReadLogAsync;

    /// <summary>Drivers INDI has given up on and that haven't been started again since.</summary>
    public IReadOnlyCollection<string> Crashed
    {
        get { lock (_sync) return _crashed.ToList(); }
    }

    public bool HasCrashed(string driver)
    {
        lock (_sync) return _crashed.Contains(driver);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = options.Value;
        // Only NOVA's own INDI server logs to its journal (not the simulator, nor your own server).
        if (!OperatingSystem.IsLinux() || !o.Backend.Equals("indi", StringComparison.OrdinalIgnoreCase) || o.IndiExternal) return;
        var since = DateTimeOffset.UtcNow - Lookback;
        var unreadable = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var now = DateTimeOffset.UtcNow;
                var text = await ReadLog(since, stoppingToken);
                since = now;
                if (text.Contains("insufficient permissions", StringComparison.OrdinalIgnoreCase))
                {
                    if (!unreadable) log.Warn("NOVA can't read INDI's log, so it can't spot drivers that crash: reinstall to fix (nova update --force)");
                    unreadable = true;
                }
                else Check(text);
                await Task.Delay(Every, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                log.Warn($"Couldn't check INDI's drivers for crashes: {ex.Message}");
                try { await Task.Delay(Every, stoppingToken); } catch (OperationCanceledException) { break; }
            }
        }
    }

    /// <summary>
    /// Reads indiserver's lines in order: a driver it gives up on is crashed until it's started again (its "pid=" line,
    /// from Drivers… or the ↻ beside it) or indiserver itself starts again. Warns once for each newly crashed driver.
    /// </summary>
    public void Check(string indiserverLog)
    {
        var newlyCrashed = new List<(string Driver, int Restarts)>();
        lock (_sync)
        {
            foreach (Match m in Line().Matches(indiserverLog))
            {
                if (m.Groups["startup"].Success)
                {
                    _crashed.Clear();
                    newlyCrashed.Clear();
                    continue;
                }
                var driver = m.Groups["driver"].Value;
                if (m.Groups["gaveup"].Success)
                {
                    if (_crashed.Add(driver)) newlyCrashed.Add((driver, int.Parse(m.Groups["n"].Value)));
                }
                else
                {
                    // Started again: no longer crashed (and no warning if that happened before this check).
                    _crashed.Remove(driver);
                    newlyCrashed.RemoveAll(c => c.Driver == driver);
                }
            }
        }
        foreach (var (driver, restarts) in newlyCrashed)
            log.Warn($"INDI gave up on {driver}: it crashed {restarts} times in a row, so its devices are gone (that's why one " +
                     "doesn't show up). That's a fault in the driver, not your equipment or NOVA. Equipment → Drivers… → ↻ starts it " +
                     "again; if it keeps crashing, look for it in INDI's issues (github.com/indilib) or send the diagnostics zip.");
    }

    // indiserver's lines (journalctl -o cat), e.g. "2026-12-20T14:17:36: Driver indi_toupcam_ccd: Terminated after #10 restarts."
    // A "pid=" line is the driver starting (first start, a restart, or started again through the control pipe).
    [GeneratedRegex(@"(?<startup>startup: indiserver)|Driver (?<driver>indi_[\w.-]+): (?:(?<gaveup>Terminated after #(?<n>\d+) restarts)|pid=)")]
    private static partial Regex Line();

    private static async Task<string> ReadLogAsync(DateTimeOffset since, CancellationToken ct)
    {
        var info = new System.Diagnostics.ProcessStartInfo("journalctl")
        {
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
        };
        foreach (var a in new[] { "-u", "indiserver", "--no-pager", "-o", "cat", "--since", $"@{since.ToUnixTimeSeconds()}" }) info.ArgumentList.Add(a);
        using var process = System.Diagnostics.Process.Start(info) ?? throw new InvalidOperationException("journalctl didn't start");
        var output = process.StandardOutput.ReadToEndAsync(ct);
        var errors = process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        return await output + await errors;
    }
}
