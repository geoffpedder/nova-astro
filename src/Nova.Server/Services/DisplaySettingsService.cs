using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Nova.Server.Services;

/// <summary>
/// How the page shows things, the same on every browser. For now the clock: "auto" (each browser's language
/// decides), "12" or "24" hours. Kept in display.json.
/// </summary>
public sealed class DisplaySettingsService
{
    public static readonly IReadOnlyList<string> ClockChoices = ["auto", "12", "24"];
    private readonly string _file;
    private readonly ActivityLog _log;
    private readonly object _sync = new();
    private Settings _settings;

    private sealed record Settings(string Clock = "auto");

    public DisplaySettingsService(IOptions<NovaOptions> options, ActivityLog log)
    {
        _file = Path.Combine(options.Value.ResolveConfigDirectory(), "display.json");
        _log = log;
        _settings = Load();
    }

    /// <summary>"auto", "12" or "24".</summary>
    public string Clock
    {
        get
        {
            lock (_sync) return _settings.Clock;
        }
    }

    public void SetClock(string? clock)
    {
        var value = clock?.Trim() ?? "";
        if (!ClockChoices.Contains(value)) throw new ArgumentException("The clock is \"auto\", \"12\" or \"24\"");
        lock (_sync)
        {
            if (_settings.Clock == value) return;
            _settings = _settings with { Clock = value };
        }
        Save();
        _log.Info(value == "auto" ? "Times follow each browser's language" : $"Times show as {value}-hour clock times");
    }

    private Settings Load()
    {
        try
        {
            if (File.Exists(_file))
            {
                var saved = JsonSerializer.Deserialize<Settings>(File.ReadAllText(_file)) ?? new Settings();
                return ClockChoices.Contains(saved.Clock) ? saved : saved with { Clock = "auto" };
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"Ignoring unreadable {_file}: {ex.Message}");
        }
        return new Settings();
    }

    private void Save()
    {
        try
        {
            string json;
            lock (_sync) json = JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true });
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, json);
        }
        catch (Exception ex)
        {
            _log.Error($"Could not save the display settings to {_file}", ex);
        }
    }
}
