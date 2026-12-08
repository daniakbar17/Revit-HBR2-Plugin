namespace BoredpileRebarBuilder.Pierhead.Models;

/// <summary>
/// Per-mark configuration including enable toggle, bar diameter, and 3D filter RGB color.
/// </summary>
public sealed class PierheadMarkConfig
{
    public string Mark { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public double Diameter_mm { get; set; } = 19.0;
    public byte ColorR { get; set; } = 0;
    public byte ColorG { get; set; } = 160;
    public byte ColorB { get; set; } = 220;
    public string Description { get; set; } = string.Empty;

    public PierheadMarkConfig Clone()
    {
        return new PierheadMarkConfig
        {
            Mark = Mark,
            Enabled = Enabled,
            Diameter_mm = Diameter_mm,
            ColorR = ColorR,
            ColorG = ColorG,
            ColorB = ColorB,
            Description = Description
        };
    }
}

/// <summary>
/// Full parametric rebar configuration for a pierhead (JSON-serializable, P147S defaults).
/// </summary>
public sealed class PierheadRebarConfig
{
    public string PresetName { get; set; } = "HBR2-Pierhead-P147S";
    public string Description { get; set; } = "HBR2 Simple Span Box 14.3m Pierhead P147S (542 bars, 18 marks H1-1..H7)";
    public string PartitionPrefix { get; set; } = "Pierhead-";
    public bool Create3DColorFilters { get; set; } = true;
    public bool EnableCanHostRebarAutoFix { get; set; } = true;

    public double Cover_mm { get; set; } = 50.0;
    public double Spacing_mm { get; set; } = 150.0;

    // Diameters & unit mass
    public double D19_mm { get; set; } = 19.0;
    public double D19UnitMassKgPerM { get; set; } = 2.2258;
    public double D32_mm { get; set; } = 32.0;
    public double D32UnitMassKgPerM { get; set; } = 6.3134;

    // Hook lengths (0 = Revit auto; >0 = explicit override)
    public double D19SeismicHookLength_mm { get; set; } = 150.0;
    public double D32StandardHookLength_mm { get; set; } = 0.0;
    public double D32AutoHookAllowance_mm { get; set; } = 264.0;

    // Counts & layout params (matching P147S CAD Barlist = 542 bars across 18 marks)
    public int H1_1_Count { get; set; } = 19;
    public int H1a_PairsPerSide { get; set; } = 12;
    public int H1_2c_Count { get; set; } = 19;
    public int H1_2b_CountPerSide { get; set; } = 12;
    public int H2_1_Count { get; set; } = 34;
    public int H2_2_Count { get; set; } = 14;
    public int H3_Count { get; set; } = 24;
    public int H4_1_LevelsPerSide { get; set; } = 6;
    public int H4_2_LevelsPerSide { get; set; } = 9;
    public int H4a_1_LevelsPerWeb { get; set; } = 3;
    public int H4a_2_LevelsPerWeb { get; set; } = 5;
    public int H5a_LevelsPerSide { get; set; } = 6;
    public int H5b_LevelsPerSide { get; set; } = 9;
    public double H5_LegLength_mm { get; set; } = 800.0;
    public int H6_2_CountPerWeb { get; set; } = 19;
    public int H6_1_CountPerWebPerSide { get; set; } = 12;
    public bool H6_1a_Enabled { get; set; } = true;
    public int H7_CountPerLayer { get; set; } = 43;
    public List<double> H7_LayerZs_mm { get; set; } = new() { 2150.0, 1620.0 };
    public List<double> WebYOffsets_mm { get; set; } = new() { -1550.0, -517.0, 517.0, 1550.0 };

    // Hook family type names in Revit
    public string Stirrup135HookName { get; set; } = "Stirrup/Tie Seismic - 135 deg.";
    public string Standard135HookName { get; set; } = "Standard - 135 deg.";

    // Per-mark configuration & 3D filter colors
    public Dictionary<string, PierheadMarkConfig> MarkConfigs { get; set; } = CreateDefaultMarkConfigs();

    public static Dictionary<string, PierheadMarkConfig> CreateDefaultMarkConfigs()
    {
        return new Dictionary<string, PierheadMarkConfig>(StringComparer.OrdinalIgnoreCase)
        {
            ["H1-1"]  = new() { Mark = "H1-1",  Diameter_mm = 19.0, ColorR = 230, ColorG = 57,  ColorB = 70,  Description = "Top transverse tie over column core" },
            ["H1a"]   = new() { Mark = "H1a",   Diameter_mm = 19.0, ColorR = 244, ColorG = 162, ColorB = 97,  Description = "Paired top transverse ties in cantilever wings" },
            ["H1-2a"] = new() { Mark = "H1-2a", Diameter_mm = 19.0, ColorR = 233, ColorG = 196, ColorB = 106, Description = "End U-stirrup at cantilever tips" },
            ["H1-2b"] = new() { Mark = "H1-2b", Diameter_mm = 19.0, ColorR = 42,  ColorG = 157, ColorB = 143, Description = "Varying U-stirrups along haunched wings" },
            ["H1-2c"] = new() { Mark = "H1-2c", Diameter_mm = 19.0, ColorR = 38,  ColorG = 70,  ColorB = 83,  Description = "Full-depth U-stirrups over column core" },
            ["H2-1"]  = new() { Mark = "H2-1",  Diameter_mm = 32.0, ColorR = 214, ColorG = 40,  ColorB = 40,  Description = "Primary top longitudinal tension bars (D32 hooked)" },
            ["H2-2"]  = new() { Mark = "H2-2",  Diameter_mm = 32.0, ColorR = 247, ColorG = 127, ColorB = 0,   Description = "Secondary top longitudinal bars (D32 straight)" },
            ["H3"]    = new() { Mark = "H3",    Diameter_mm = 19.0, ColorR = 69,  ColorG = 123, ColorB = 157, Description = "Longitudinal X-Z U-stirrup" },
            ["H4-1"]  = new() { Mark = "H4-1",  Diameter_mm = 19.0, ColorR = 29,  ColorG = 53,  ColorB = 87,  Description = "Upper block outer face horizontal longitudinal ties" },
            ["H4-2"]  = new() { Mark = "H4-2",  Diameter_mm = 19.0, ColorR = 168, ColorG = 218, ColorB = 220, Description = "Lower haunch outer face horizontal longitudinal ties" },
            ["H4a-1"] = new() { Mark = "H4a-1", Diameter_mm = 19.0, ColorR = 109, ColorG = 89,  ColorB = 122, Description = "Upper block interior web horizontal ties" },
            ["H4a-2"] = new() { Mark = "H4a-2", Diameter_mm = 19.0, ColorR = 181, ColorG = 101, ColorB = 118, Description = "Lower haunch interior web horizontal ties" },
            ["H5a"]   = new() { Mark = "H5a",   Diameter_mm = 19.0, ColorR = 229, ColorG = 107, ColorB = 111, Description = "Upper block horizontal end U-bars" },
            ["H5b"]   = new() { Mark = "H5b",   Diameter_mm = 19.0, ColorR = 234, ColorG = 172, ColorB = 139, Description = "Lower haunch horizontal end U-bars" },
            ["H6-1"]  = new() { Mark = "H6-1",  Diameter_mm = 19.0, ColorR = 82,  ColorG = 183, ColorB = 136, Description = "Varying vertical web ties in cantilever wings" },
            ["H6-1a"] = new() { Mark = "H6-1a", Diameter_mm = 19.0, ColorR = 116, ColorG = 198, ColorB = 157, Description = "Single vertical web ties at cantilever tips" },
            ["H6-2"]  = new() { Mark = "H6-2",  Diameter_mm = 19.0, ColorR = 45,  ColorG = 106, ColorB = 79,  Description = "Vertical web ties over column core" },
            ["H7"]    = new() { Mark = "H7",    Diameter_mm = 19.0, ColorR = 142, ColorG = 202, ColorB = 230, Description = "Interior horizontal transverse cross-ties (2 layers)" }
        };
    }

    public static PierheadRebarConfig CreateHbr2P147SDefault() => new();

    public PierheadRebarConfig Clone()
    {
        var copy = new PierheadRebarConfig
        {
            PresetName = PresetName,
            Description = Description,
            PartitionPrefix = PartitionPrefix,
            Create3DColorFilters = Create3DColorFilters,
            EnableCanHostRebarAutoFix = EnableCanHostRebarAutoFix,
            Cover_mm = Cover_mm,
            Spacing_mm = Spacing_mm,
            D19_mm = D19_mm,
            D19UnitMassKgPerM = D19UnitMassKgPerM,
            D32_mm = D32_mm,
            D32UnitMassKgPerM = D32UnitMassKgPerM,
            D19SeismicHookLength_mm = D19SeismicHookLength_mm,
            D32StandardHookLength_mm = D32StandardHookLength_mm,
            D32AutoHookAllowance_mm = D32AutoHookAllowance_mm,
            H1_1_Count = H1_1_Count,
            H1a_PairsPerSide = H1a_PairsPerSide,
            H1_2c_Count = H1_2c_Count,
            H1_2b_CountPerSide = H1_2b_CountPerSide,
            H2_1_Count = H2_1_Count,
            H2_2_Count = H2_2_Count,
            H3_Count = H3_Count,
            H4_1_LevelsPerSide = H4_1_LevelsPerSide,
            H4_2_LevelsPerSide = H4_2_LevelsPerSide,
            H4a_1_LevelsPerWeb = H4a_1_LevelsPerWeb,
            H4a_2_LevelsPerWeb = H4a_2_LevelsPerWeb,
            H5a_LevelsPerSide = H5a_LevelsPerSide,
            H5b_LevelsPerSide = H5b_LevelsPerSide,
            H5_LegLength_mm = H5_LegLength_mm,
            H6_2_CountPerWeb = H6_2_CountPerWeb,
            H6_1_CountPerWebPerSide = H6_1_CountPerWebPerSide,
            H6_1a_Enabled = H6_1a_Enabled,
            H7_CountPerLayer = H7_CountPerLayer,
            H7_LayerZs_mm = new List<double>(H7_LayerZs_mm),
            WebYOffsets_mm = new List<double>(WebYOffsets_mm),
            Stirrup135HookName = Stirrup135HookName,
            Standard135HookName = Standard135HookName,
            MarkConfigs = new Dictionary<string, PierheadMarkConfig>(StringComparer.OrdinalIgnoreCase)
        };

        foreach (KeyValuePair<string, PierheadMarkConfig> kvp in MarkConfigs)
        {
            copy.MarkConfigs[kvp.Key] = kvp.Value.Clone();
        }

        return copy;
    }
}
