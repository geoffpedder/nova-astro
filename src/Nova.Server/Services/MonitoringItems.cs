using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Nova.Core.Equipment;
using Nova.Indi;

namespace Nova.Server.Services;

/// <summary>
/// Something added to the Monitoring tab: one of NOVA's own readings (<paramref name="Reading"/>, by the name the page
/// gives it), or a value a device's driver reports (<paramref name="Device"/>, <paramref name="Property"/> and
/// <paramref name="Element"/>).
/// </summary>
/// <param name="Element">Null for a switch with one choice on at a time, shown as that choice.</param>
/// <param name="Label">What the driver calls it, kept to show it by while the device is away.</param>
/// <param name="Chart">Whether it has a chart as well as a tile.</param>
public sealed record MonitoringItem(
    string? Reading = null, string? Device = null, string? Property = null, string? Element = null, string? Label = null, bool Chart = false)
{
    public string Id => Reading ?? $"{Device}|{Property}|{Element}";

    [JsonIgnore]
    public bool IsDriverValue => Reading is null;
}

/// <summary>A driver value now.</summary>
/// <param name="Text">As the driver would have it shown.</param>
/// <param name="Number">Null when it isn't one.</param>
public sealed record MonitoringValue(string Text, double? Number);

/// <param name="Values">The driver values among the items, by id: one that can't be read now isn't in it.</param>
public sealed record MonitoringStatus(IReadOnlyList<MonitoringItem> Items, IReadOnlyDictionary<string, MonitoringValue> Values);

/// <summary>
/// What the user has added to the Monitoring tab, in their order and the same on every browser. Kept in
/// monitoring.json. It only ever reads from the devices.
/// </summary>
public sealed class MonitoringItems
{
    public const int Most = 40;
    private const int LongestText = 200;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private readonly string _file;
    private readonly EquipmentService _equipment;
    private readonly ActivityLog _log;
    private readonly object _sync = new();
    private IReadOnlyList<MonitoringItem> _items;

    private sealed record Settings(List<MonitoringItem>? Items = null);

    public MonitoringItems(IOptions<NovaOptions> options, EquipmentService equipment, ActivityLog log)
    {
        (_equipment, _log) = (equipment, log);
        _file = Path.Combine(options.Value.ResolveConfigDirectory(), "monitoring.json");
        _items = Load();
    }

    public IReadOnlyList<MonitoringItem> Items
    {
        get
        {
            lock (_sync) return _items;
        }
    }

    public MonitoringStatus Status
    {
        get
        {
            var items = Items;
            var values = new Dictionary<string, MonitoringValue>();
            var provider = _equipment.Provider;
            if (items.Any(i => i.IsDriverValue) && provider.IsConnected && provider.Settings is { } settings)
            {
                // Not from a device that's disconnected: the driver server may still remember what it last said.
                var connected = provider.Devices.Where(d => d.IsConnected).Select(d => d.Name).ToHashSet();
                foreach (var item in items)
                    if (item.IsDriverValue && connected.Contains(item.Device!)
                        && settings.GetProperty(item.Device!, item.Property!) is { } property && Read(property, item.Element) is { } value)
                        values[item.Id] = value;
            }
            return new MonitoringStatus(items, values);
        }
    }

    /// <summary>Sets what's on the tab, in this order.</summary>
    public void Set(IReadOnlyList<MonitoringItem> items)
    {
        if (items.Count > Most) throw new ArgumentException($"The Monitoring tab takes at most {Most} items");
        if (items.Any(i => i is null || !IsValid(i))) throw new ArgumentException("An item is one of NOVA's readings, or a device's property");
        if (items.DistinctBy(i => i.Id).Count() != items.Count) throw new ArgumentException("An item can only be there once");
        lock (_sync) _items = items.ToList();
        Save();
    }

    private static bool IsValid(MonitoringItem item) =>
        (item.Reading is not null
            ? item.Reading.Trim().Length > 0 && item.Device is null && item.Property is null && item.Element is null
            : !string.IsNullOrWhiteSpace(item.Device) && !string.IsNullOrWhiteSpace(item.Property))
        && new[] { item.Reading, item.Device, item.Property, item.Element, item.Label }.All(t => t is null || t.Length <= LongestText);

    /// <summary>One value out of a driver's property. Image data and values that can only be set have none.</summary>
    private static MonitoringValue? Read(DeviceProperty property, string? element)
    {
        if (property.Kind == DevicePropertyKind.Blob || property.Permission == "wo") return null;
        if (element is null)
        {
            if (property.Kind != DevicePropertyKind.Switch) return null;
            var on = string.Join(", ", property.Elements.Where(e => e.Value == "On").Select(Name));
            return new MonitoringValue(on.Length > 0 ? on : "None", null);
        }
        if (property.Elements.FirstOrDefault(e => e.Name == element) is not { } found) return null;
        var text = found.Display.Trim();
        if (property.Kind != DevicePropertyKind.Number) return text.Length > 0 ? new MonitoringValue(text, null) : null;
        // As it's shown where that's a plain number ("8.40"), else what it stands for ("5:35:17").
        return IndiNumber.TryParse(double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? text : found.Value, out var number)
            ? new MonitoringValue(text, number)
            : null;
    }

    private static string Name(DevicePropertyElement e) => string.IsNullOrWhiteSpace(e.Label) ? e.Name : e.Label;

    private IReadOnlyList<MonitoringItem> Load()
    {
        try
        {
            if (File.Exists(_file))
                return (JsonSerializer.Deserialize<Settings>(File.ReadAllText(_file))?.Items ?? [])
                    .Where(i => i is not null && IsValid(i)).DistinctBy(i => i.Id).Take(Most).ToList();
        }
        catch (Exception ex)
        {
            _log.Warn($"Ignoring unreadable {_file}: {ex.Message}");
        }
        return [];
    }

    private void Save()
    {
        try
        {
            string json;
            lock (_sync) json = JsonSerializer.Serialize(new Settings(_items.ToList()), Json);
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, json);
        }
        catch (Exception ex)
        {
            _log.Error($"Could not save what's on the Monitoring tab to {_file}", ex);
        }
    }
}
