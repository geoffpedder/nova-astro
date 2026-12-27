using System.Text.Json;

namespace Nova.Server.Services;

/// <summary>
/// A plan as a file to take to another computer and back: the plan in a small envelope that says what it is and
/// which version of the format, so a NOVA too old for it can say so.
/// </summary>
public static class PlanFile
{
    public const string Format = "nova-plan";
    public const int Version = 1;
    public const string Extension = ".nova-plan.json";
    private const int MaxLength = 1_000_000;
    private const string NotAPlan = "That isn't a NOVA plan file";

    private sealed record Envelope(string Format, int Version, Sequence Plan);

    public static string FileName(Sequence plan) => (ImagingService.FolderName(plan.Name) ?? "plan") + Extension;

    /// <exception cref="ArgumentException">The plan isn't complete enough to use (as when saving it).</exception>
    public static string Write(Sequence plan)
    {
        if (plan.Validate() is { } problem) throw new ArgumentException(problem);
        return Wrap(Format, plan);
    }

    /// <summary>
    /// Reads a plan file (or a saved sequence copied from NOVA's own folder), checked as when saving, with anything
    /// it leaves out at its default.
    /// </summary>
    /// <exception cref="ArgumentException">It isn't a plan, or something in it can't be used.</exception>
    public static Sequence Parse(string text)
    {
        var (format, plan) = Read(text, NotAPlan);
        if (format == TemplateFile.Format)
            throw new ArgumentException("That's a template, not a plan: upload it in the templates window (File, then New from template…)");
        if (format is not (null or Format)) throw new ArgumentException(NotAPlan);
        plan = Complete(plan, NotAPlan);
        return plan.Validate() is { } problem ? throw new ArgumentException(problem) : plan;
    }

    /// <summary>A plan in its envelope, as <see cref="Read"/> takes it.</summary>
    internal static string Wrap(string format, Sequence plan) =>
        JsonSerializer.Serialize(new Envelope(format, Version, plan), Sequence.Json);

    /// <summary>
    /// What a file holds, as it's written there (see <see cref="Complete"/>), and the format its envelope gives: null
    /// without an envelope.
    /// </summary>
    /// <param name="notOne">What to say about a file that isn't one of NOVA's.</param>
    internal static (string? Format, Sequence Plan) Read(string text, string notOne)
    {
        if (text.Length > MaxLength) throw new ArgumentException(notOne);
        string? name = null;
        Sequence? plan;
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw new ArgumentException(notOne);
            if (root.TryGetProperty("format", out var format))
            {
                name = format.ValueKind == JsonValueKind.String ? format.GetString() : null;
                if (name is not (Format or TemplateFile.Format)
                    || !root.TryGetProperty("version", out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var version)
                    || !root.TryGetProperty("plan", out var inner) || inner.ValueKind != JsonValueKind.Object)
                    throw new ArgumentException(notOne);
                if (version > Version)
                    throw new ArgumentException($"That {(name == Format ? "plan" : "template")} was made by a newer NOVA: update this one to open it");
                root = inner;
            }
            if (!root.TryGetProperty("targets", out _) && !root.TryGetProperty("rows", out _)) throw new ArgumentException(notOne);
            plan = root.Deserialize<Sequence>(Sequence.Json);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException(ex.Path is { Length: > 1 } path
                ? $"That {(name == TemplateFile.Format ? "template" : "plan")} file has a mistake at {path.TrimStart('$', '.')}"
                : notOne);
        }
        return (name, plan ?? throw new ArgumentException(notOne));
    }

    /// <summary>
    /// A plan with anything it leaves out at its default, and its targets in <see cref="Sequence.Targets"/>: the
    /// records say these are never null, but JSON can leave them out.
    /// </summary>
    internal static Sequence Complete(Sequence plan, string notOne)
    {
        plan = plan with { Name = plan.Name ?? "", Start = plan.Start ?? new SequenceStart(), Rows = plan.Rows ?? [] };
        var targets = new List<SequenceTargetPlan>();
        foreach (var target in plan.Plans)
        {
            if (target is null || target.Rows is { } rows && rows.Any(r => r is null)) throw new ArgumentException(notOne);
            if (target.Target is { } t && (t.Ra is null || t.Dec is null))
                throw new ArgumentException($"{(string.IsNullOrWhiteSpace(t.Name) ? "A target" : t.Name)} has no coordinates");
            targets.Add(target with { Rows = target.Rows ?? [] });
        }
        return plan with
        {
            Target = null, Rows = [], Order = SequenceOrder.ByRow, LiveStack = false, Targets = targets,
            Dither = plan.DitherSettings, Autofocus = plan.AutofocusSettings, End = plan.EndSettings,
            MeridianFlip = plan.MeridianFlipSettings, Flats = plan.FlatsSettings, Weather = plan.WeatherSettings,
        };
    }
}
