using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nova.Server.Services;
using Xunit;

namespace Nova.Tests;

public sealed class DisplaySettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nova-display-" + Guid.NewGuid().ToString("N"));

    private DisplaySettingsService Make() =>
        new(Options.Create(new NovaOptions { ConfigDirectory = _dir }), new ActivityLog(new NullHubContext(), NullLogger<ActivityLog>.Instance));

    [Fact]
    public void ClockStartsAutomaticAndIsKept()
    {
        Assert.Equal("auto", Make().Clock);
        Make().SetClock("24");
        Assert.Equal("24", Make().Clock);
        Make().SetClock("12");
        Assert.Equal("12", Make().Clock);
    }

    [Fact]
    public void RefusesOtherClocks()
    {
        var display = Make();
        Assert.Throws<ArgumentException>(() => display.SetClock("13"));
        Assert.Throws<ArgumentException>(() => display.SetClock(null));
        Assert.Equal("auto", display.Clock);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }
}
