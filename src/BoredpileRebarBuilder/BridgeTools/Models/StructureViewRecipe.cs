using System.Globalization;

namespace BoredpileRebarBuilder.BridgeTools.Models;

/// <summary>The kind of structural view a preset recipe asks for.</summary>
public enum StructureViewKind
{
    SideElevation,
    FrontElevation,
    PlanTop,
    LongitudinalSection,
    TransverseSection,
    SpliceSections,
    ThreeD
}

/// <summary>How the longitudinal (Memanjang) axis of the element is resolved.</summary>
public enum LongitudinalAxisStrategy
{
    /// <summary>Use the longer horizontal side of the element bounding box.</summary>
    LongerSide,

    /// <summary>Use the family instance basis X axis, falling back to the longer side when invalid.</summary>
    InstanceBasisX
}

/// <summary>
/// Pure (Revit-free) description of which views a structural preset produces, plus its naming
/// defaults. Keeping this free of RevitAPI lets the view planning be unit tested.
/// </summary>
public sealed record StructureViewRecipe(
    StructureViewPreset Preset,
    IReadOnlyList<StructureViewKind> Views,
    string DefaultPrefix,
    string SheetNameTemplate,
    LongitudinalAxisStrategy? AxisStrategy)
{
    /// <summary>Formats the sheet name template with a view prefix.</summary>
    public string BuildSheetName(string prefix) =>
        string.Format(CultureInfo.InvariantCulture, SheetNameTemplate, prefix ?? string.Empty);

    /// <summary>True when this recipe produces the given view kind.</summary>
    public bool HasView(StructureViewKind kind) => Views.Contains(kind);

    /// <summary>Reads the matching <see cref="ViewGenerationOptions"/> toggle for a view kind.</summary>
    public static bool IsEnabled(ViewGenerationOptions options, StructureViewKind kind)
    {
        ArgumentNullException.ThrowIfNull(options);

        return kind switch
        {
            StructureViewKind.SideElevation => options.IncludeElevation,
            StructureViewKind.FrontElevation => options.IncludeFrontElevation,
            StructureViewKind.PlanTop => options.IncludePlanTop,
            StructureViewKind.LongitudinalSection => options.IncludeLongitudinalSection,
            StructureViewKind.TransverseSection => options.IncludeTransverseSection,
            StructureViewKind.SpliceSections => options.IncludeSpliceSections,
            StructureViewKind.ThreeD => options.IncludeThreeD,
            _ => false
        };
    }

    /// <summary>Writes the matching <see cref="ViewGenerationOptions"/> toggle for a view kind.</summary>
    public static void SetEnabled(ViewGenerationOptions options, StructureViewKind kind, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(options);

        switch (kind)
        {
            case StructureViewKind.SideElevation:
                options.IncludeElevation = enabled;
                break;
            case StructureViewKind.FrontElevation:
                options.IncludeFrontElevation = enabled;
                break;
            case StructureViewKind.PlanTop:
                options.IncludePlanTop = enabled;
                break;
            case StructureViewKind.LongitudinalSection:
                options.IncludeLongitudinalSection = enabled;
                break;
            case StructureViewKind.TransverseSection:
                options.IncludeTransverseSection = enabled;
                break;
            case StructureViewKind.SpliceSections:
                options.IncludeSpliceSections = enabled;
                break;
            case StructureViewKind.ThreeD:
                options.IncludeThreeD = enabled;
                break;
        }
    }

    /// <summary>
    /// Resets every view toggle so exactly the recipe's views are enabled. This guarantees a
    /// preset never inherits a toggle that belongs to another preset.
    /// </summary>
    public void ApplyViewDefaults(ViewGenerationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        foreach (StructureViewKind kind in Enum.GetValues<StructureViewKind>())
        {
            SetEnabled(options, kind, HasView(kind));
        }
    }

    /// <summary>
    /// Fills preset, prefix, sheet naming and view toggles with this recipe's defaults.
    /// A caller may still override <see cref="ViewGenerationOptions.ViewPrefix"/> afterwards
    /// (e.g. with the element Mark).
    /// </summary>
    public void ApplyDefaults(ViewGenerationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.Preset = Preset;
        options.ViewPrefix = DefaultPrefix;
        options.SheetNumber = $"S-{DefaultPrefix}";
        options.SheetName = BuildSheetName(DefaultPrefix);

        ApplyViewDefaults(options);
    }

    public static StructureViewRecipe ForPreset(StructureViewPreset preset) => preset switch
    {
        StructureViewPreset.BoredPile => BoredPile,
        StructureViewPreset.PileCap => PileCap,
        StructureViewPreset.Kolom => Kolom,
        StructureViewPreset.Pierhead => Pierhead,
        StructureViewPreset.PedestalLrb => PedestalLrb,
        _ => BoredPile
    };

    public static StructureViewRecipe BoredPile { get; } = new(
        StructureViewPreset.BoredPile,
        [
            StructureViewKind.SideElevation,
            StructureViewKind.SpliceSections,
            StructureViewKind.ThreeD
        ],
        "BP-01",
        "Detail Tulangan Bored Pile {0}",
        AxisStrategy: null);

    public static StructureViewRecipe PileCap { get; } = new(
        StructureViewPreset.PileCap,
        [
            StructureViewKind.PlanTop,
            StructureViewKind.LongitudinalSection,
            StructureViewKind.TransverseSection,
            StructureViewKind.ThreeD
        ],
        "PC-01",
        "Detail Tulangan Pile Cap {0}",
        LongitudinalAxisStrategy.LongerSide);

    public static StructureViewRecipe Kolom { get; } = new(
        StructureViewPreset.Kolom,
        [
            StructureViewKind.FrontElevation,
            StructureViewKind.SpliceSections,
            StructureViewKind.ThreeD
        ],
        "K-01",
        "Detail Tulangan Kolom {0}",
        AxisStrategy: null);

    public static StructureViewRecipe Pierhead { get; } = new(
        StructureViewPreset.Pierhead,
        [
            StructureViewKind.PlanTop,
            StructureViewKind.FrontElevation,
            StructureViewKind.LongitudinalSection,
            StructureViewKind.TransverseSection,
            StructureViewKind.ThreeD
        ],
        "PH-01",
        "Detail Tulangan Pierhead {0}",
        LongitudinalAxisStrategy.InstanceBasisX);

    public static StructureViewRecipe PedestalLrb { get; } = new(
        StructureViewPreset.PedestalLrb,
        [
            StructureViewKind.PlanTop,
            StructureViewKind.LongitudinalSection,
            StructureViewKind.TransverseSection,
            StructureViewKind.ThreeD
        ],
        "PD-01",
        "Detail Tulangan Pedestal LRB {0}",
        LongitudinalAxisStrategy.InstanceBasisX);
}

/// <summary>
/// Guesses the structural preset from element naming metadata. The matching order is deliberately
/// most-specific-first so, for example, "Pier Head" is never mistaken for a "Pile Cap".
/// </summary>
public static class StructureViewPresetResolver
{
    private static readonly string[] PedestalLrbHints = ["lrb", "pedestal"];

    private static readonly string[] PierheadHints = ["pierhead", "pier head", "piercap", "pier cap"];

    /// <summary>
    /// Explicit pile wording. Checked before the loose "bearing" / "head" hints so that
    /// "Bearing Pile" and "Pile Head" stay Bored Pile instead of Pedestal LRB / Pierhead.
    /// </summary>
    private static readonly string[] BoredPileHints =
        ["bored pile", "bored", "bore pile", "bor pile", "drilled pile", "drilled shaft", "bearing pile", "pile head"];

    private static readonly string[] KolomHints = ["kolom", "column", "pilar"];
    private static readonly string[] PileCapHints = ["pilecap", "pile cap", "cap", "poer"];

    /// <summary>
    /// Resolves a preset from element metadata. All textual fields are matched case-insensitively
    /// as substrings, in the priority order Pedestal LRB â†’ Pierhead â†’ Bored Pile â†’ Kolom â†’ Pile Cap,
    /// then the category name decides between Kolom and the Bored Pile fallback.
    /// </summary>
    public static StructureViewPreset Resolve(
        string? categoryName,
        string? familyName,
        string? typeName,
        string? elementName,
        string? mark = null)
    {
        string combined = BuildCombinedText(categoryName, familyName, typeName, elementName, mark);

        if (ContainsAny(combined, PedestalLrbHints))
        {
            return StructureViewPreset.PedestalLrb;
        }

        if (ContainsAny(combined, PierheadHints))
        {
            return StructureViewPreset.Pierhead;
        }

        if (ContainsAny(combined, BoredPileHints))
        {
            return StructureViewPreset.BoredPile;
        }

        // A bare "bearing" is an elastomeric bearing (Pedestal LRB), never a pile.
        if (combined.Contains("bearing", StringComparison.Ordinal)
            && !combined.Contains("pile", StringComparison.Ordinal))
        {
            return StructureViewPreset.PedestalLrb;
        }

        if (ContainsAny(combined, KolomHints))
        {
            return StructureViewPreset.Kolom;
        }

        if (ContainsAny(combined, PileCapHints))
        {
            return StructureViewPreset.PileCap;
        }

        return IsColumnCategory(categoryName)
            ? StructureViewPreset.Kolom
            : StructureViewPreset.BoredPile;
    }

    /// <summary>Convenience overload for callers that only have free-form element info.</summary>
    public static StructureViewPreset Resolve(string? elementInfo)
    {
        return Resolve(categoryName: null, familyName: elementInfo, typeName: null, elementName: null, mark: null);
    }

    /// <summary>True when the category name denotes structural columns.</summary>
    public static bool IsColumnCategory(string? categoryName)
    {
        if (string.IsNullOrWhiteSpace(categoryName))
        {
            return false;
        }

        string lowered = categoryName.Trim().ToLowerInvariant();
        return lowered.Contains("column", StringComparison.Ordinal)
            || lowered.Contains("kolom", StringComparison.Ordinal);
    }

    private static string BuildCombinedText(params string?[] parts)
    {
        List<string> pieces = [];
        foreach (string? part in parts)
        {
            if (!string.IsNullOrWhiteSpace(part))
            {
                pieces.Add(part.Trim());
            }
        }

        return string.Join(" | ", pieces).ToLowerInvariant();
    }

    private static bool ContainsAny(string haystack, string[] needles)
    {
        if (haystack.Length == 0)
        {
            return false;
        }

        foreach (string needle in needles)
        {
            if (haystack.Contains(needle, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
