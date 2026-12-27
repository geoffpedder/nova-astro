using Microsoft.Extensions.Options;

namespace Nova.Server.Services;

/// <summary>The saved plan templates, one <see cref="TemplateFile"/> each in the settings folder's <c>templates</c>.</summary>
public sealed class SequenceTemplateService(IOptions<NovaOptions> options, ActivityLog log)
{
    private readonly string _folder = Path.Combine(options.Value.ResolveConfigDirectory(), "templates");

    public IReadOnlyList<string> Names() =>
        Directory.Exists(_folder)
            ? Directory.GetFiles(_folder, "*.json").Select(Path.GetFileNameWithoutExtension).OfType<string>().Order().ToList()
            : [];

    /// <summary>A template by name (its file's), or null.</summary>
    /// <exception cref="ArgumentException">Its file can't be read as a template.</exception>
    public Sequence? Load(string name) =>
        Existing(name) is { } saved ? TemplateFile.Parse(File.ReadAllText(PathOf(saved))) with { Name = saved } : null;

    /// <summary>Saves a plan as a template under its name, with the frames of one of its targets.</summary>
    /// <param name="replace">Write over a template of the same name.</param>
    /// <exception cref="ArgumentException">It has no name, or something in it can't be used.</exception>
    /// <exception cref="InvalidOperationException">There's one of that name already.</exception>
    public void Save(Sequence plan, int target = 0, bool replace = false)
    {
        var name = SafeName(plan.Name);
        var text = TemplateFile.Write(TemplateFile.FromPlan(plan, target) with { Name = name });
        var existing = Existing(name);
        if (existing is not null && !replace) throw new InvalidOperationException($"There's already a template called '{existing}'");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(PathOf(existing ?? name), text);
        log.Info($"Saved template '{existing ?? name}'");
    }

    public void Delete(string name)
    {
        var existing = Existing(name) ?? throw new ArgumentException($"No template called '{name}'");
        File.Delete(PathOf(existing));
        log.Info($"Deleted template '{existing}'");
    }

    /// <summary>The saved template of that name, as it's written there: "lrgb" is the same as "LRGB".</summary>
    private string? Existing(string name)
    {
        var safe = SafeName(name);
        var names = Names();
        return names.FirstOrDefault(n => n == safe) ?? names.FirstOrDefault(n => n.Equals(safe, StringComparison.OrdinalIgnoreCase));
    }

    private static string SafeName(string? name) =>
        ImagingService.FolderName(name) ?? throw new ArgumentException("Give the template a name");

    private string PathOf(string name) => Path.Combine(_folder, name + ".json");
}
