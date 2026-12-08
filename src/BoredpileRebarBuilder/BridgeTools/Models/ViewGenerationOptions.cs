namespace BoredpileRebarBuilder.BridgeTools.Models;

public enum StructureViewPreset
{
    BoredPile = 0,
    PileCap = 1,
    Kolom = 2,
    Pierhead = 3,
    PedestalLrb = 4
}

public sealed class ViewGenerationOptions
{
    public StructureViewPreset Preset { get; set; } = StructureViewPreset.BoredPile;

    /// <summary>Prefix for created view names, e.g. "BP-01" or "PC-01".</summary>
    public string ViewPrefix { get; set; } = "BP-01";

    /// <summary>Scale denominator for Elevation (Tampak) views (e.g. 50 for 1:50).</summary>
    public int ElevationScale { get; set; } = 50;

    /// <summary>Scale denominator for Section (Potongan) views (e.g. 20 for 1:20).</summary>
    public int SectionScale { get; set; } = 20;

    /// <summary>Scale denominator for 3D isometric views (e.g. 50 for 1:50).</summary>
    public int ThreeDScale { get; set; } = 50;

    /// <summary>Optional ViewTemplate ElementId.Value for Elevation (Tampak) views (-1 = none).</summary>
    public long ElevationTemplateIdValue { get; set; } = -1;

    /// <summary>Optional ViewTemplate ElementId.Value for Section (Potongan) views (-1 = none).</summary>
    public long SectionTemplateIdValue { get; set; } = -1;

    /// <summary>Optional ViewTemplate ElementId.Value for 3D isometric views (-1 = none).</summary>
    public long ThreeDTemplateIdValue { get; set; } = -1;

    /// <summary>Isolate the target element in generated views/sections (hide everything else).</summary>
    public bool IsolateTargetElement { get; set; } = true;

    // View toggles (each view kind has exactly one flag; presets never share/overwrite them).
    /// <summary>Tampak Samping (side elevation, full height) - Bored Pile.</summary>
    public bool IncludeElevation { get; set; } = true;

    /// <summary>Tampak Depan (front elevation, full height looking from the front face) - Kolom / Pierhead.</summary>
    public bool IncludeFrontElevation { get; set; } = true;

    /// <summary>Tampak Atas (plan view cut looking down) - Pile Cap / Pierhead / Pedestal LRB.</summary>
    public bool IncludePlanTop { get; set; } = true;

    /// <summary>Potongan Memanjang (longitudinal section through the centre).</summary>
    public bool IncludeLongitudinalSection { get; set; } = true;

    /// <summary>Potongan Melintang (transverse section through the centre).</summary>
    public bool IncludeTransverseSection { get; set; } = true;

    /// <summary>Potongan horizontal per zona sambungan besi - Bored Pile / Kolom.</summary>
    public bool IncludeSpliceSections { get; set; } = true;

    /// <summary>3D isometric view with a section box.</summary>
    public bool IncludeThreeD { get; set; } = true;

    /// <summary>
    /// Merge nearby longitudinal bar end elevations within this tolerance (mm) into a single splice zone.
    /// </summary>
    public double SpliceMergeToleranceMm { get; set; } = 300.0;

    // Sheet placement
    public bool CreateSheet { get; set; } = true;
    public long TitleBlockTypeIdValue { get; set; } = -1;
    public string SheetNumber { get; set; } = "S-BP-01";
    public string SheetName { get; set; } = "Detail Tulangan Bored Pile";
    public bool ActivateSheetAfterCreate { get; set; } = true;
}

public sealed record GeneratedViewInfo(
    long ViewIdValue,
    string Name,
    string Kind,
    double? ElevationMeters = null);

public sealed class ViewGenerationResult
{
    public List<GeneratedViewInfo> CreatedViews { get; } = [];
    public long? CreatedSheetIdValue { get; set; }
    public string? CreatedSheetNumber { get; set; }
    public string? CreatedSheetName { get; set; }
    public int PlacedViewportCount { get; set; }
    public int DetectedSpliceZoneCount { get; set; }
    public List<string> Notes { get; } = [];
    public List<string> Warnings { get; } = [];
}
