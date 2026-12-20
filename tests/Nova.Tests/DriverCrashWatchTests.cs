using Microsoft.Extensions.Logging.Abstractions;
using Nova.Server.Services;
using Opts = Microsoft.Extensions.Options.Options;

namespace Nova.Tests;

public class DriverCrashWatchTests
{
    private static (DriverCrashWatch Watch, ActivityLog Log) Make()
    {
        var log = new ActivityLog(new NullHubContext(), NullLogger<ActivityLog>.Instance);
        return (new DriverCrashWatch(log, Opts.Create(new NovaOptions { Backend = "Indi" })), log);
    }

    private static List<string> Warnings(ActivityLog log) => log.Recent.Where(e => e.Level == "warn").Select(e => e.Message).ToList();

    // indiserver's own lines, as journalctl -o cat prints them: a camera driver crashing until indiserver gives up.
    private static string CrashLoop(string driver, int restarts = 10)
    {
        var lines = new List<string> { $"2026-12-20T14:17:00: Driver {driver}: pid=1822 rfd=10 wfd=10 efd=11" };
        for (var i = 0; i < restarts; i++)
        {
            lines.Add($"2026-12-20T14:17:{24 + i}: Driver {driver}: read EOF");
            lines.Add($"2026-12-20T14:17:{24 + i}: Driver {driver}: restart #{i}");
            lines.Add($"2026-12-20T14:17:{24 + i}: Driver {driver}: pid={2797 + i} rfd=10 wfd=10 efd=11");
        }
        lines.Add($"2026-12-20T14:17:36: Driver {driver}: read EOF");
        lines.Add($"2026-12-20T14:17:36: Driver {driver}: Terminated after #{restarts} restarts.");
        return string.Join('\n', lines) + "\n";
    }

    [Fact]
    public void ADriverIndiGivesUpOnIsCrashedAndSaidOnce()
    {
        var (watch, log) = Make();
        watch.Check("2026-12-20T14:17:00: startup: indiserver -v -f /run/nova-indi/control indi_toupcam_ccd indi_playerone_ccd\n" +
                    CrashLoop("indi_toupcam_ccd") + CrashLoop("indi_playerone_ccd") +
                    "2026-12-20T14:17:41: Driver indi_asi_wheel: Searching for HID Device VID: 0x3c3 PID: 0x1f01\n");

        Assert.Equal(["indi_playerone_ccd", "indi_toupcam_ccd"], watch.Crashed.Order());
        Assert.True(watch.HasCrashed("indi_toupcam_ccd"));
        Assert.False(watch.HasCrashed("indi_asi_wheel"));
        var warnings = Warnings(log);
        Assert.Equal(2, warnings.Count);
        Assert.Contains(warnings, w => w.StartsWith("INDI gave up on indi_toupcam_ccd: it crashed 10 times in a row"));

        // The same lines read again (the next check overlaps by a second): no second warning.
        watch.Check("2026-12-20T14:17:36: Driver indi_toupcam_ccd: Terminated after #10 restarts.\n");
        Assert.Equal(2, Warnings(log).Count);
    }

    [Fact]
    public void StartingItAgainOrRestartingIndiClearsIt()
    {
        var (watch, log) = Make();
        watch.Check(CrashLoop("indi_toupcam_ccd") + CrashLoop("indi_playerone_ccd"));

        // ↻ in Drivers… starts it through indiserver's control pipe: a new pid line.
        watch.Check("2026-12-20T14:30:00: Driver indi_toupcam_ccd: pid=4000 rfd=10 wfd=10 efd=11\n");
        Assert.False(watch.HasCrashed("indi_toupcam_ccd"));
        Assert.True(watch.HasCrashed("indi_playerone_ccd"));

        // indiserver itself started again: everything starts afresh.
        watch.Check("2026-12-20T14:40:00: startup: indiserver -v -f /run/nova-indi/control indi_playerone_ccd\n");
        Assert.Empty(watch.Crashed);

        // Crashing again after that is news again.
        watch.Check(CrashLoop("indi_playerone_ccd"));
        Assert.Equal(3, Warnings(log).Count);
    }

    [Fact]
    public void AGiveUpFollowedByAStartInOneReadIsNotWarnedAbout()
    {
        var (watch, log) = Make();
        // Both within one check: by the time NOVA looks, the driver is running again.
        watch.Check(CrashLoop("indi_toupcam_ccd") + "2026-12-20T14:17:50: Driver indi_toupcam_ccd: pid=5000 rfd=10 wfd=10 efd=11\n");
        Assert.Empty(watch.Crashed);
        Assert.Empty(Warnings(log));
    }

    [Fact]
    public void DriversDialogMarksACrashedDriver()
    {
        var root = Path.Combine(Path.GetTempPath(), "nova-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var bin = Directory.CreateDirectory(Path.Combine(root, "bin")).FullName;
            File.WriteAllText(Path.Combine(bin, "indi_toupcam_ccd"), "");
            File.WriteAllText(Path.Combine(bin, "indi_asi_wheel"), "");
            var env = Path.Combine(root, "indi.env");
            File.WriteAllText(env, "INDI_DRIVERS=\"indi_toupcam_ccd indi_asi_wheel\"\n");
            var options = Opts.Create(new NovaOptions
            {
                Backend = "Indi", ConfigDirectory = Path.Combine(root, "config"), IndiEnvFile = env, IndiDriversFolder = root,
                IndiBinFolders = [bin], IndiPort = 1,
            });
            var log = new ActivityLog(new NullHubContext(), NullLogger<ActivityLog>.Instance);
            var crashes = new DriverCrashWatch(log, options);
            crashes.Check(CrashLoop("indi_toupcam_ccd"));
            var setup = new DriverSetupService(new EquipmentService(options, log), options, log, crashes);

            var drivers = setup.Setup().Drivers.ToDictionary(d => d.Exec);
            Assert.True(drivers["indi_toupcam_ccd"].Crashed);
            Assert.False(drivers["indi_asi_wheel"].Crashed);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}
