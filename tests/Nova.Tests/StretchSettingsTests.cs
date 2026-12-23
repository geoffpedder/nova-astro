using Nova.Core.Imaging;

namespace Nova.Tests;

public class StretchSettingsTests
{
    private static readonly ImageStatistics Sky = new(800, 60000, 1010, 1000, 12);

    [Fact]
    public void Left_out_it_is_the_automatic_stretch()
    {
        Assert.Equal(StretchSettings.Auto, StretchSettings.From(null, null, null));
        var (auto, same) = (Preview.StretchMap(Sky), Preview.StretchMap(Sky, StretchSettings.Auto));
        foreach (var v in new float[] { 800, 950, 1000, 1100, 5000, 60000 }) Assert.Equal(auto(v), same(v));
        Assert.InRange(auto(1000), 58, 70); // the sky at a quarter
    }

    [Fact]
    public void Each_control_does_what_it_says()
    {
        var auto = Preview.StretchMap(Sky);
        Assert.InRange(Preview.StretchMap(Sky, new(Background: 0.5))(1000), 120, 135);
        // A black point nearer the sky turns more of the noise below it black.
        Assert.True(auto(975) > 0);
        Assert.Equal(0, Preview.StretchMap(Sky, new(Shadows: -1))(975));
        // A lower white point brightens, and what's above it is white.
        var bright = Preview.StretchMap(Sky, new(White: 0.5));
        Assert.True(bright(1100) > auto(1100));
        Assert.Equal(255, bright(60000));
    }

    [Fact]
    public void Values_are_kept_within_reason()
    {
        Assert.Equal(new StretchSettings(0.8, -0.2, 0.2), StretchSettings.From(9, 5, -1));
        Assert.Equal(new StretchSettings(0.3, -2.8, 1), StretchSettings.From(0.3001, null, null));
        Assert.Throws<ArgumentException>(() => StretchSettings.From(double.NaN, null, null));
    }

    [Fact]
    public void Stretched_previews_say_where_each_colours_sky_and_noise_are()
    {
        var random = new Random(3);
        var image = new RawImage(400, 300, Enumerable.Range(0, 400 * 300).Select(_ => (float)random.Next(900, 1100)).ToArray(), 16);

        Assert.All(Preview.RenderColor(image, BayerPattern.RGGB, 200).Levels!, l => Assert.InRange(l.Sky, 0.3, 0.7));
        Assert.Equal(3, Preview.RenderColor(image, BayerPattern.RGGB, 200).Levels!.Count);
        Assert.Equal(3, Preview.RenderColor(image, BayerPattern.RGGB, 1600).Levels!.Count); // shown at full resolution
        Assert.Null(Preview.RenderColor(image, BayerPattern.RGGB, 1600, stretch: false).Levels);
        Assert.True(Assert.Single(Preview.Render(image).Levels!).Noise > 0);
        Assert.Null(Preview.Render(image, stretch: false).Levels);
    }
}
