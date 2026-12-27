namespace Nova.Server.Services;

/// <summary>
/// A plan template: a plan's shared settings and one target's frames, with the target itself left open. As a file it's
/// a plan file (<see cref="PlanFile"/>) with a format of its own, and NOVA keeps its templates as the same files.
/// </summary>
public static class TemplateFile
{
    public const string Format = "nova-template";
    public const string Extension = ".nova-template.json";
    private const string NotATemplate = "That isn't a NOVA template file";

    public static string FileName(Sequence template) => (ImagingService.FolderName(template.Name) ?? "template") + Extension;

    /// <summary>
    /// A plan as a template: its settings, and the frames, order, minimum altitude and live stacking of one of its
    /// targets. Where that target is, how it's framed and its start and stop times (that night's) are left out.
    /// </summary>
    /// <param name="target">Which target's frames, from 0.</param>
    /// <exception cref="ArgumentException">There's no such target, or something in the plan can't be used.</exception>
    public static Sequence FromPlan(Sequence plan, int target = 0)
    {
        // Coordinates don't matter here, so a target still without them is fine.
        if (plan.Targets is { } listed) plan = plan with { Targets = listed.Select(t => t is null ? t! : t with { Target = null }).ToList() };
        plan = PlanFile.Complete(plan with { Target = null }, NotATemplate);
        if (target < 0 || target >= plan.Targets!.Count) throw new ArgumentException("The plan has no such target");
        var template = plan with { Targets = [plan.Targets[target] with { Target = null, StartAfter = null, StopAt = null }] };

        // Checked as a plan is, with a target standing in for the one it will get.
        var standIn = new SequenceTarget("Target", "00:00:00", "+00:00:00");
        return (template with { Targets = [template.Targets[0] with { Target = standIn }] }).Validate() is { } problem
            ? throw new ArgumentException(problem)
            : template;
    }

    /// <exception cref="ArgumentException">Something in it can't be used.</exception>
    public static string Write(Sequence template) => PlanFile.Wrap(Format, FromPlan(template));

    /// <exception cref="ArgumentException">It isn't a template, or something in it can't be used.</exception>
    public static Sequence Parse(string text)
    {
        var (format, template) = PlanFile.Read(text, NotATemplate);
        if (format == PlanFile.Format)
            throw new ArgumentException("That's a plan, not a template: open it with File, then Upload a plan…, and save it as a template from there");
        return format == Format ? FromPlan(template) : throw new ArgumentException(NotATemplate);
    }
}
