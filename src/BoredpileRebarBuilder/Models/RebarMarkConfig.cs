namespace BoredpileRebarBuilder.Models;

/// <summary>
/// Per-mark visibility and 3D color filter configuration shared across rebar builders.
/// </summary>
public sealed class RebarMarkConfig
{
    public string Mark { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public byte ColorR { get; set; } = 128;
    public byte ColorG { get; set; } = 128;
    public byte ColorB { get; set; } = 128;
    public string Description { get; set; } = string.Empty;

    public RebarMarkConfig Clone()
    {
        return new RebarMarkConfig
        {
            Mark = Mark,
            Enabled = Enabled,
            ColorR = ColorR,
            ColorG = ColorG,
            ColorB = ColorB,
            Description = Description
        };
    }

    public static bool IsMarkEnabled(IReadOnlyDictionary<string, RebarMarkConfig>? map, string mark)
    {
        if (map is null || string.IsNullOrWhiteSpace(mark))
            return true;

        return !map.TryGetValue(mark, out RebarMarkConfig? mc) || mc.Enabled;
    }

    public static Dictionary<string, RebarMarkConfig> CloneMap(IReadOnlyDictionary<string, RebarMarkConfig>? source)
    {
        var copy = new Dictionary<string, RebarMarkConfig>(StringComparer.OrdinalIgnoreCase);
        if (source is null)
            return copy;

        foreach (KeyValuePair<string, RebarMarkConfig> kvp in source)
        {
            copy[kvp.Key] = kvp.Value.Clone();
        }
        return copy;
    }
}
