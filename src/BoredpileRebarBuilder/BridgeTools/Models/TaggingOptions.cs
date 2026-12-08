namespace BoredpileRebarBuilder.BridgeTools.Models;

public enum TaggingScope
{
    ActiveView = 0,
    SelectedRebars = 1,
    SelectedHosts = 2
}

public enum PlacementMode
{
    /// <summary>
    /// Push tags outside concrete host bounding box onto 4 clean rails (Top/Bottom/Left/Right).
    /// Best for bridge sections &amp; elevations (Pier, Pier Head, Pile Cap, Abutment, Box Girder).
    /// </summary>
    OutsideHostRails = 0,

    /// <summary>
    /// Keep MRA &amp; tags near the rebar zone with clean local paper-space offsets.
    /// Best for wide plan views (Deck Slab, Pile Cap Plan).
    /// </summary>
    PlanLocalOffset = 1
}

public enum LeaderStyle
{
    OrthogonalElbow = 0,
    Straight = 1,
    NoLeader = 2
}

public enum HybridStrategy
{
    AutoHybrid = 0,
    MraOnly = 1,
    CategoryTagOnly = 2
}

public enum RailSide
{
    Top = 0,
    Bottom = 1,
    Left = 2,
    Right = 3
}

/// <summary>
/// Named combinations of the paper-space spacing values
/// (<see cref="TaggingOptions.HostOffsetMm"/>, <see cref="TaggingOptions.TagSpacingMm"/>,
/// <see cref="TaggingOptions.TierStepMm"/>). <see cref="Custom"/> means the three
/// values do not match any named preset.
/// </summary>
public enum SpacingPreset
{
    Compact = 0,
    Standard = 1,
    Spacious = 2,
    Custom = 3
}

public sealed class TaggingOptions
{
    public long TagTypeIdValue { get; set; } = -1;
    public long MraTypeIdValue { get; set; } = -1;

    public TaggingScope Scope { get; set; } = TaggingScope.ActiveView;
    public PlacementMode PlacementMode { get; set; } = PlacementMode.OutsideHostRails;
    public LeaderStyle LeaderStyle { get; set; } = LeaderStyle.OrthogonalElbow;
    public HybridStrategy Strategy { get; set; } = HybridStrategy.AutoHybrid;

    /// <summary>Paper-space offset from concrete host outline (mm).</summary>
    public double HostOffsetMm { get; set; } = 8.0;

    /// <summary>Minimum paper-space gap between placed tags/annotations (mm).</summary>
    public double TagSpacingMm { get; set; } = 2.5;

    /// <summary>Paper-space step per stacked MRA or tag tier (mm).</summary>
    public double TierStepMm { get; set; } = 7.0;

    /// <summary>Paper-space offset between an MRA tag head and its dimension line (mm).</summary>
    public double MraTagOffsetMm { get; set; } = 2.0;

    /// <summary>When true, only one rebar per Rebar Type (RebarBarType) is tagged/annotated per view to avoid duplicate notation clutter.</summary>
    public bool OneTagPerRebarType { get; set; } = true;

    /// <summary>Named spacing preset the three mm values correspond to (does not change them by itself).</summary>
    public SpacingPreset SpacingPreset { get; set; } = SpacingPreset.Standard;

    public bool SkipAlreadyTagged { get; set; } = true;
    public bool IncludeRebarInSystem { get; set; } = true;
    public bool AvoidConcreteHostInterior { get; set; } = true;

    /// <summary>Returns the canonical (HostOffsetMm, TagSpacingMm, TierStepMm) triple for a preset.</summary>
    public static (double HostOffsetMm, double TagSpacingMm, double TierStepMm) GetPresetValues(
        SpacingPreset preset)
    {
        return preset switch
        {
            SpacingPreset.Compact => (5.0, 1.5, 5.0),
            SpacingPreset.Spacious => (12.0, 4.0, 10.0),
            _ => (8.0, 2.5, 7.0)
        };
    }

    /// <summary>
    /// Finds the preset whose values match the supplied spacing triple within
    /// <c>0.001</c> mm, or <see cref="SpacingPreset.Custom"/> when none does.
    /// </summary>
    public static SpacingPreset DetectPreset(
        double hostOffsetMm,
        double tagSpacingMm,
        double tierStepMm)
    {
        const double tolerance = 0.001;

        foreach (SpacingPreset candidate in new[]
                 {
                     SpacingPreset.Compact,
                     SpacingPreset.Standard,
                     SpacingPreset.Spacious
                 })
        {
            (double hostOffset, double tagSpacing, double tierStep) = GetPresetValues(candidate);

            if (Math.Abs(hostOffset - hostOffsetMm) <= tolerance &&
                Math.Abs(tagSpacing - tagSpacingMm) <= tolerance &&
                Math.Abs(tierStep - tierStepMm) <= tolerance)
            {
                return candidate;
            }
        }

        return SpacingPreset.Custom;
    }
}
