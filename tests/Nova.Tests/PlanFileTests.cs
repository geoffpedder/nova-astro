using Nova.Server.Services;

namespace Nova.Tests;

public class PlanFileTests
{
    private static Sequence Plan() => new(
        "Autumn galaxies", null, new SequenceStart(CoolTo: -5), [],
        Dither: new SequenceDither(EveryFrames: 2),
        Targets:
        [
            new(new SequenceTarget("M 31", "00:42:44", "+41:16:09", 35), [new("L", 300, 24, Gain: 100), new("Ha", 600, 8)],
                SequenceOrder.Cycle, StopAt: "01:30", MinAltitude: 30, LiveStack: true),
            new(new SequenceTarget("M 33", "01:33:51", "+30:39:37"), [new(null, 120, 30)], StartAfter: "01:30"),
        ],
        Weather: new SequenceWeather(false, 20));

    [Fact]
    public void A_plan_comes_back_as_it_was()
    {
        var plan = Plan();
        var back = PlanFile.Parse(PlanFile.Write(plan));

        Assert.Equal(plan.Name, back.Name);
        Assert.Equal(plan.Start, back.Start);
        Assert.Equal(plan.Dither, back.Dither);
        Assert.Equal(plan.Weather, back.Weather);
        Assert.Equal(2, back.Targets!.Count);
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(plan.Targets![i].Rows, back.Targets[i].Rows);
            Assert.True(SameButRows(plan.Targets[i], back.Targets[i]));
        }
    }

    private static bool SameButRows(SequenceTargetPlan a, SequenceTargetPlan b)
    {
        List<SequenceRow> none = [];
        return a with { Rows = none } == b with { Rows = none };
    }

    [Fact]
    public void An_old_single_target_sequence_opens_with_the_defaults_filled_in()
    {
        var plan = PlanFile.Parse("""
            { "name": "Old", "target": { "name": "M 42", "ra": "05:35:17", "dec": "-05:23:28" },
              "rows": [ { "filter": "L", "exposureSeconds": 60, "count": 10 } ] }
            """);

        var target = Assert.Single(plan.Targets!);
        Assert.Equal("M 42", target.Target!.Name);
        Assert.Equal(new SequenceStart(), plan.Start);
        Assert.NotNull(plan.Dither);
        Assert.NotNull(plan.Autofocus);
        Assert.NotNull(plan.End);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "format": "something-else", "version": 1, "plan": {} }""")]
    [InlineData("""{ "format": "nova-plan", "version": 1 }""")]
    [InlineData("""{ "format": 3, "version": "x", "plan": [] }""")]
    [InlineData("""{ "name": "x", "targets": [ null ] }""")]
    public void Other_files_are_refused(string text) =>
        Assert.Equal("That isn't a NOVA plan file", Assert.Throws<ArgumentException>(() => PlanFile.Parse(text)).Message);

    [Fact]
    public void A_newer_format_says_to_update() =>
        Assert.Contains("newer NOVA", Assert.Throws<ArgumentException>(() =>
            PlanFile.Parse("""{ "format": "nova-plan", "version": 2, "plan": {} }""")).Message);

    [Theory]
    [InlineData("\"exposureSeconds\": 300", "\"exposureSeconds\": 99999", "exposure must be")]
    [InlineData("\"exposureSeconds\": 300", "\"exposureSeconds\": \"long\"", "mistake at")]
    [InlineData("\"ra\": \"00:42:44\"", "\"ra\": \"nowhere\"", "coordinates")]
    [InlineData("\"ra\": \"00:42:44\"", "\"ra\": null", "coordinates")]
    public void Values_that_cannot_be_used_are_named(string was, string now, string says)
    {
        var text = PlanFile.Write(Plan());
        Assert.Contains(was, text);
        Assert.Contains(says, Assert.Throws<ArgumentException>(() => PlanFile.Parse(text.Replace(was, now))).Message);
    }

    [Fact]
    public void An_unfinished_plan_is_not_written() =>
        Assert.Throws<ArgumentException>(() => PlanFile.Write(Plan() with { Targets = [new(new SequenceTarget("", "", ""), [])] }));
}
