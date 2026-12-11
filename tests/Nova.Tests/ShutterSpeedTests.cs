using Nova.Indi;
using Xunit;

namespace Nova.Tests;

public class ShutterSpeedTests
{
    [Theory]
    [InlineData("1/50", 0.02)]
    [InlineData("1/4000", 0.00025)]
    [InlineData("0.3", 0.3)]
    [InlineData("2.5", 2.5)]
    [InlineData("30", 30)]
    [InlineData(" 1/8 ", 0.125)]
    public void ReadsGphotoLabels(string label, double seconds) =>
        Assert.Equal(seconds, IndiCamera.ParseShutterSpeed(label)!.Value, 9);

    [Theory]
    [InlineData("bulb")]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("1/0")]
    public void IgnoresOthers(string label) => Assert.Null(IndiCamera.ParseShutterSpeed(label));
}
