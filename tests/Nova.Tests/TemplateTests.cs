using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Nova.Core.Equipment;
using Nova.Server.Services;
using Opts = Microsoft.Extensions.Options.Options;

namespace Nova.Tests;

/// <summary>Plan templates: a plan's settings and one target's frames, without the target.</summary>
public sealed class TemplateTests : IDisposable
{
    private readonly string _config = Path.Combine(Path.GetTempPath(), "nova-templates-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_config, recursive: true); } catch (IOException) { }
    }

    private SequenceTemplateService Service() => new(
        Opts.Create(new NovaOptions { Backend = "Simulator", ConfigDirectory = _config }),
        new ActivityLog(new NullHubContext(), NullLogger<ActivityLog>.Instance));

    private static Sequence Plan(string name = "LRGB") => new(
        name, null, new SequenceStart(CoolTo: -5, MatchRotation: false), [],
        Dither: new SequenceDither(EveryFrames: 2, RaOnly: true),
        Autofocus: new SequenceAutofocus(AfterFilterChange: true, EveryFrames: 40),
        End: new SequenceEnd(WarmCamera: true, Park: true, StopAt: "05:30"),
        MeridianFlip: new SequenceMeridianFlip(MinutesAfterMeridian: 7),
        Targets:
        [
            new(new SequenceTarget("M 31", "00:42:44", "+41:16:09", 35),
                [new("L", 300, 24, Gain: 100, Binning: 1), new("Ha", 600, 8, Enabled: false)],
                SequenceOrder.Cycle, StartAfter: "21:30", StopAt: "01:30", MinAltitude: 30, LiveStack: true),
            new(new SequenceTarget("M 33", "01:33:51", "+30:39:37"), [new("R", 120, 30, Iso: "800", FrameType: FrameType.Flat)]),
        ],
        Flats: new SequenceFlats(true), Weather: new SequenceWeather(false, 20));

    private static string Text(object value) => JsonSerializer.Serialize(value, Sequence.Json);

    [Fact]
    public void KeepsTheSettingsAndFramesButNotTheTarget()
    {
        var plan = Plan();
        var template = TemplateFile.Parse(TemplateFile.Write(TemplateFile.FromPlan(plan)));

        // Everything but the target and that night's times comes back as it was.
        var open = plan.Targets![0] with { Target = null, StartAfter = null, StopAt = null };
        Assert.Equal(Text(plan with { Targets = [open] }), Text(template));
    }

    [Fact]
    public void NothingOfTheTargetIsInTheFile()
    {
        var text = TemplateFile.Write(Plan());
        foreach (var secret in new[] { "M 31", "00:42:44", "41:16:09", "21:30", "01:30", "M 33" }) Assert.DoesNotContain(secret, text);
    }

    [Fact]
    public void TakesTheFramesOfTheTargetAskedFor()
    {
        var template = TemplateFile.FromPlan(Plan(), 1);
        Assert.Equal(Plan().Targets![1].Rows, Assert.Single(template.Targets!).Rows);
        Assert.Throws<ArgumentException>(() => TemplateFile.FromPlan(Plan(), 2));
        Assert.Throws<ArgumentException>(() => TemplateFile.FromPlan(Plan(), -1));
    }

    [Fact]
    public void ATargetStillToBeFilledInIsFine()
    {
        // What a new plan is: Slew & centre on, and a target without a name or coordinates.
        var fresh = Plan() with { Targets = [new(new SequenceTarget("", "", ""), [new("L", 300, 25)])] };
        Assert.NotNull(fresh.Validate());
        Assert.True(TemplateFile.FromPlan(fresh).Start.CenterTarget);
        Assert.Single(TemplateFile.FromPlan(fresh with { Targets = [fresh.Targets![0] with { Target = null }] }).Targets!);
    }

    [Fact]
    public void AnOldSingleTargetPlanCanBecomeOne()
    {
        var old = new Sequence("Old", new SequenceTarget("M 42", "05:35:17", "-05:23:28"), new SequenceStart(), [new("L", 60, 10)], SequenceOrder.Cycle);
        var target = Assert.Single(TemplateFile.FromPlan(old).Targets!);
        Assert.Null(target.Target);
        Assert.Equal(SequenceOrder.Cycle, target.Order);
        Assert.Equal(old.Rows, target.Rows);
    }

    [Fact]
    public void FramesAndSettingsAreCheckedAsAPlansAre()
    {
        Sequence With(params SequenceRow[] rows) => Plan() with { Targets = [new(null, [.. rows])] };
        Assert.Contains("at least one row", Assert.Throws<ArgumentException>(() => TemplateFile.FromPlan(With())).Message);
        Assert.Contains("exposure must be", Assert.Throws<ArgumentException>(() => TemplateFile.FromPlan(With(new SequenceRow("L", 99999, 1)))).Message);
        Assert.Contains("Cooling", Assert.Throws<ArgumentException>(() =>
            TemplateFile.FromPlan(Plan() with { Start = new SequenceStart(CoolTo: 99) })).Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "format": "something-else", "version": 1, "plan": { "rows": [] } }""")]
    [InlineData("""{ "format": "nova-template", "version": 1 }""")]
    [InlineData("""{ "name": "A saved sequence", "rows": [ { "exposureSeconds": 60, "count": 10 } ] }""")]
    [InlineData("""{ "format": "nova-template", "version": 1, "plan": { "targets": [ null ] } }""")]
    public void OtherFilesAreRefused(string text) =>
        Assert.Equal("That isn't a NOVA template file", Assert.Throws<ArgumentException>(() => TemplateFile.Parse(text)).Message);

    [Fact]
    public void PlansAndTemplatesSayWhichTheyAre()
    {
        Assert.StartsWith("That's a plan, not a template", Assert.Throws<ArgumentException>(() => TemplateFile.Parse(PlanFile.Write(Plan()))).Message);
        Assert.StartsWith("That's a template, not a plan", Assert.Throws<ArgumentException>(() => PlanFile.Parse(TemplateFile.Write(Plan()))).Message);
        Assert.Contains("That template was made by a newer NOVA", Assert.Throws<ArgumentException>(() =>
            TemplateFile.Parse("""{ "format": "nova-template", "version": 2, "plan": {} }""")).Message);
    }

    [Fact]
    public void ATargetPutInAFileByHandIsLeftOut()
    {
        var text = TemplateFile.Write(Plan()).Replace("\"target\": null,\n        \"rows\"", "\"target\": { \"name\": \"M 31\", \"ra\": \"x\" },\n        \"rows\"");
        Assert.Contains("M 31", text);
        Assert.Null(TemplateFile.Parse(text).Targets![0].Target);
    }

    [Fact]
    public void SavesLoadsAndDeletes()
    {
        var templates = Service();
        Assert.Empty(templates.Names());
        Assert.Null(templates.Load("LRGB"));

        templates.Save(Plan("Broadband / LRGB"), 1);
        Assert.Equal(["Broadband - LRGB"], templates.Names());
        var loaded = templates.Load("Broadband / LRGB")!;
        Assert.Equal("Broadband - LRGB", loaded.Name);
        Assert.Equal(Plan().Targets![1].Rows, loaded.Targets![0].Rows);

        // What's kept is a template file: a copy of it can be uploaded elsewhere.
        var file = Directory.GetFiles(Path.Combine(_config, "templates")).Single();
        Assert.Equal(Text(loaded), Text(TemplateFile.Parse(File.ReadAllText(file))));

        templates.Delete("Broadband - LRGB");
        Assert.Empty(templates.Names());
        Assert.Throws<ArgumentException>(() => templates.Delete("Broadband - LRGB"));
    }

    [Fact]
    public void ReplacesOneOnlyWhenAsked()
    {
        var templates = Service();
        templates.Save(Plan("LRGB"));
        Assert.Contains("already a template called 'LRGB'", Assert.Throws<InvalidOperationException>(() => templates.Save(Plan("lrgb"), 1)).Message);
        Assert.Equal(2, templates.Load("LRGB")!.Targets![0].Rows.Count);

        templates.Save(Plan("lrgb"), 1, replace: true);
        Assert.Equal(["LRGB"], templates.Names()); // not one beside it
        Assert.Single(templates.Load("LRGB")!.Targets![0].Rows);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("..")]
    public void NeedsAName(string name) =>
        Assert.Equal("Give the template a name", Assert.Throws<ArgumentException>(() => Service().Save(Plan(name))).Message);

    [Fact]
    public void ANameStaysInTheTemplatesFolder()
    {
        var templates = Service();
        templates.Save(Plan("../../sites"));
        Assert.Single(Directory.GetFiles(_config, "*", SearchOption.AllDirectories));
        Assert.Single(templates.Names());
        Assert.Null(templates.Load("../outside"));
    }
}
