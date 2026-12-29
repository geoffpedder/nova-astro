using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nova.Server.Services;

namespace Nova.Tests;

public class PowerBoxServiceTests : IDisposable
{
    private readonly string _config = Path.Combine(Path.GetTempPath(), "nova-tests-" + Guid.NewGuid().ToString("N"));
    private bool _planRunning;

    public void Dispose()
    {
        if (Directory.Exists(_config)) Directory.Delete(_config, recursive: true);
    }

    private async Task<(PowerBoxService, EquipmentService)> StartAsync()
    {
        var options = Options.Create(new NovaOptions { Backend = "Simulator", ConfigDirectory = _config });
        var log = new ActivityLog(new NullHubContext(), NullLogger<ActivityLog>.Instance);
        var equipment = new EquipmentService(options, log);
        await equipment.ConnectAsync(CancellationToken.None);
        return (new PowerBoxService(equipment, () => _planRunning, options, log), equipment);
    }

    [Fact]
    public async Task AnOutputMarkedAlwaysOnCantBeSwitchedOff()
    {
        var (power, equipment) = await StartAsync();
        await using var _ = equipment;
        power.SetKeep("1", true);
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => power.SetOutputAsync("1", false));
        Assert.Contains("stay on", refused.Message);
        Assert.True(power.Status!.Outputs[0] is { On: true, Keep: true });
        Assert.Throws<InvalidOperationException>(() => power.SetKeep("4", true)); // it's off

        // Remembered after a restart, and undone by the button.
        var (again, other) = await StartAsync();
        await using var __ = other;
        Assert.True(again.Status!.Outputs[0].Keep);
        again.SetKeep("1", false);
        await again.SetOutputAsync("1", false);
        Assert.False(again.Status!.Outputs[0].On);
    }

    [Fact]
    public async Task WhileAPlanRunsOnlyTheDewHeatersCanBeChanged()
    {
        var (power, equipment) = await StartAsync();
        await using var _ = equipment;
        _planRunning = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => power.SetOutputAsync("2", false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => power.SetOutputAsync("4", true));
        await power.SetDewAsync("2", true, 60, null);
        Assert.True(power.Status!.DewHeaters[1] is { On: true, Level: 60 });
        Assert.NotNull(power.Status!.Locked);
        await Assert.ThrowsAsync<ArgumentException>(() => power.SetDewAsync("2", null, 140, null));
        await Assert.ThrowsAsync<ArgumentException>(() => power.SetDewAsync("9", true, null, null));
    }
}
