using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.PedestalLrb.Models;

public enum PedestalLrbHookOrientation
{
    Right = 0,
    Left = 1
}

public sealed class PedestalLrbUHairpinConfig
{
    public bool Enabled { get; set; } = true;
    public string BarTypeName { get; set; } = "B1 LRB";
    public string ShapeName { get; set; } = "M_02";
    public double BarDiameter_mm { get; set; } = 19.0;
    public int Quantity { get; set; } = 8;

    /// <summary>Centerline distance below pedestal top face (mm).</summary>
    public double TopClearance_mm { get; set; } = 78.5;

    /// <summary>Centerline embedment depth below pedestal bottom face into pierhead (mm).</summary>
    public double BottomEmbedment_mm { get; set; } = 516.0;

    /// <summary>Clearance from concrete outer face to bar centerline along span direction (mm).</summary>
    public double SpanEndClearance_mm { get; set; } = 59.5;

    /// <summary>Clearance from concrete outer face to outermost bar centerline along array direction (mm).</summary>
    public double ArraySideClearance_mm { get; set; } = 78.6;

    public bool IncludeHooks { get; set; } = true;
    public string HookTypeName { get; set; } = "Standard - 90 deg.";
    public PedestalLrbHookOrientation StartHookOrientation { get; set; } = PedestalLrbHookOrientation.Left;
    public PedestalLrbHookOrientation EndHookOrientation { get; set; } = PedestalLrbHookOrientation.Left;
    public double StartHookRotation_deg { get; set; } = 0.0;
    public double EndHookRotation_deg { get; set; } = 0.0;

    public PedestalLrbUHairpinConfig Clone() => new()
    {
        Enabled = Enabled,
        BarTypeName = BarTypeName,
        ShapeName = ShapeName,
        BarDiameter_mm = BarDiameter_mm,
        Quantity = Quantity,
        TopClearance_mm = TopClearance_mm,
        BottomEmbedment_mm = BottomEmbedment_mm,
        SpanEndClearance_mm = SpanEndClearance_mm,
        ArraySideClearance_mm = ArraySideClearance_mm,
        IncludeHooks = IncludeHooks,
        HookTypeName = HookTypeName,
        StartHookOrientation = StartHookOrientation,
        EndHookOrientation = EndHookOrientation,
        StartHookRotation_deg = StartHookRotation_deg,
        EndHookRotation_deg = EndHookRotation_deg
    };
}

public sealed class PedestalLrbStirrupConfig
{
    public bool Enabled { get; set; } = true;
    public string BarTypeName { get; set; } = "B3";
    public string ShapeName { get; set; } = "Rebar Shape 6";
    public double BarDiameter_mm { get; set; } = 15.9;
    public int Quantity { get; set; } = 2;
    public double Spacing_mm { get; set; } = 100.0;

    /// <summary>Centerline Z of the lowest stirrup layer above pedestal bottom (mm).</summary>
    public double BottomOffset_mm { get; set; } = 8.0;

    /// <summary>Optional fixed outer width along X (mm). Used when AutoScaleX is false.</summary>
    public double OuterWidthX_mm { get; set; } = 800.0;

    /// <summary>Optional fixed outer width along Y (mm). Used when AutoScaleY is false.</summary>
    public double OuterWidthY_mm { get; set; } = 1050.0;

    /// <summary>If true, outer width X = (LengthX - 2 * CoverSide) * ScaleRatioX.</summary>
    public bool AutoScaleX { get; set; } = true;
    public double ScaleRatioX { get; set; } = 1.0;

    /// <summary>If true, outer width Y = (WidthY - 2 * CoverSide) * ScaleRatioY.</summary>
    public bool AutoScaleY { get; set; } = true;
    public double ScaleRatioY { get; set; } = 1.0;

    public string HookTypeName { get; set; } = "Stirrup/Tie Seismic - 135 deg.";
    public PedestalLrbHookOrientation StartHookOrientation { get; set; } = PedestalLrbHookOrientation.Right;
    public PedestalLrbHookOrientation EndHookOrientation { get; set; } = PedestalLrbHookOrientation.Right;
    public double StartHookRotation_deg { get; set; } = 0.0;
    public double EndHookRotation_deg { get; set; } = 0.0;

    public PedestalLrbStirrupConfig Clone() => new()
    {
        Enabled = Enabled,
        BarTypeName = BarTypeName,
        ShapeName = ShapeName,
        BarDiameter_mm = BarDiameter_mm,
        Quantity = Quantity,
        Spacing_mm = Spacing_mm,
        BottomOffset_mm = BottomOffset_mm,
        OuterWidthX_mm = OuterWidthX_mm,
        OuterWidthY_mm = OuterWidthY_mm,
        AutoScaleX = AutoScaleX,
        ScaleRatioX = ScaleRatioX,
        AutoScaleY = AutoScaleY,
        ScaleRatioY = ScaleRatioY,
        HookTypeName = HookTypeName,
        StartHookOrientation = StartHookOrientation,
        EndHookOrientation = EndHookOrientation,
        StartHookRotation_deg = StartHookRotation_deg,
        EndHookRotation_deg = EndHookRotation_deg
    };
}

public sealed class PedestalLrbNamingConfig
{
    public string CommentTagPrefix { get; set; } = "PedestalLRBBuilder:";
    public string ScheduleMark { get; set; } = "5";
    public bool ReplaceExistingBuilderBars { get; set; } = true;
    public bool SetUnobscuredInActive3D { get; set; } = true;
    public bool Create3DColorFilters { get; set; } = true;

    public PedestalLrbNamingConfig Clone() => new()
    {
        CommentTagPrefix = CommentTagPrefix,
        ScheduleMark = ScheduleMark,
        ReplaceExistingBuilderBars = ReplaceExistingBuilderBars,
        SetUnobscuredInActive3D = SetUnobscuredInActive3D,
        Create3DColorFilters = Create3DColorFilters
    };
}

public sealed class PedestalLrbRebarConfig
{
    public string PresetName { get; set; } = "HBR2-PedestalLRB-P147S";
    public bool UseHostCoverParameters { get; set; } = true;
    public double CoverSide_mm { get; set; } = 50.0;
    public double CoverTop_mm { get; set; } = 50.0;
    public double CoverBot_mm { get; set; } = 50.0;
    public bool AutoTransferMissingStandards { get; set; } = true;
    public string StandardTemplateRvtPath { get; set; } =
        @"D:\HARBOUR ROAD 2\DATA BIM\LOD 350\Tulangan Selatan\Struktur Dimensi P147.S Tulangan TPLT 2.rvt";

    public PedestalLrbUHairpinConfig B1 { get; set; } = new();
    public PedestalLrbUHairpinConfig B2 { get; set; } = new();
    public PedestalLrbStirrupConfig B3 { get; set; } = new();
    public PedestalLrbStirrupConfig B4 { get; set; } = new();
    public PedestalLrbStirrupConfig B5 { get; set; } = new();
    public PedestalLrbNamingConfig Naming { get; set; } = new();
    public Dictionary<string, RebarMarkConfig> MarkConfigs { get; set; } = CreateDefaultMarkConfigs();

    public static Dictionary<string, RebarMarkConfig> CreateDefaultMarkConfigs()
    {
        return new Dictionary<string, RebarMarkConfig>(StringComparer.OrdinalIgnoreCase)
        {
            ["B1 LRB"] = new() { Mark = "B1 LRB", ColorR = 230, ColorG = 57,  ColorB = 70,  Description = "U-Bar utama arah Y (B1 LRB)" },
            ["B2"]     = new() { Mark = "B2",     ColorR = 244, ColorG = 162, ColorB = 97,  Description = "U-Bar sekunder arah X (B2)" },
            ["B3"]     = new() { Mark = "B3",     ColorR = 42,  ColorG = 157, ColorB = 143, Description = "Sengkang keliling luar (B3)" },
            ["B4"]     = new() { Mark = "B4",     ColorR = 69,  ColorG = 123, ColorB = 157, Description = "Sengkang dalam Y (B4)" },
            ["B5"]     = new() { Mark = "B5",     ColorR = 109, ColorG = 89,  ColorB = 122, Description = "Sengkang dalam X (B5)" },
        };
    }

    public PedestalLrbRebarConfig Clone() => new()
    {
        PresetName = PresetName,
        UseHostCoverParameters = UseHostCoverParameters,
        CoverSide_mm = CoverSide_mm,
        CoverTop_mm = CoverTop_mm,
        CoverBot_mm = CoverBot_mm,
        AutoTransferMissingStandards = AutoTransferMissingStandards,
        StandardTemplateRvtPath = StandardTemplateRvtPath,
        B1 = B1.Clone(),
        B2 = B2.Clone(),
        B3 = B3.Clone(),
        B4 = B4.Clone(),
        B5 = B5.Clone(),
        Naming = Naming.Clone(),
        MarkConfigs = RebarMarkConfig.CloneMap(MarkConfigs)
    };

    public static PedestalLrbRebarConfig CreateHbr2P147SDefault()
    {
        return new PedestalLrbRebarConfig
        {
            PresetName = "HBR2-PedestalLRB-P147S",
            UseHostCoverParameters = true,
            CoverSide_mm = 50.0,
            CoverTop_mm = 50.0,
            CoverBot_mm = 50.0,
            B1 = new PedestalLrbUHairpinConfig
            {
                Enabled = true,
                BarTypeName = "B1 LRB",
                ShapeName = "M_02",
                BarDiameter_mm = 19.0,
                Quantity = 8,
                TopClearance_mm = 78.5,
                BottomEmbedment_mm = 516.0,
                SpanEndClearance_mm = 59.5,
                ArraySideClearance_mm = 78.6,
                IncludeHooks = true,
                HookTypeName = "Standard - 90 deg."
            },
            B2 = new PedestalLrbUHairpinConfig
            {
                Enabled = true,
                BarTypeName = "B2",
                ShapeName = "M_02",
                BarDiameter_mm = 19.1,
                Quantity = 11,
                TopClearance_mm = 67.5,
                BottomEmbedment_mm = 524.9,
                SpanEndClearance_mm = 78.5,
                ArraySideClearance_mm = 75.45,
                IncludeHooks = true,
                HookTypeName = "Standard - 90 deg."
            },
            B3 = new PedestalLrbStirrupConfig
            {
                Enabled = true,
                BarTypeName = "B3",
                ShapeName = "Rebar Shape 6",
                BarDiameter_mm = 15.9,
                Quantity = 2,
                Spacing_mm = 100.0,
                BottomOffset_mm = 8.0,
                OuterWidthX_mm = 800.0,
                OuterWidthY_mm = 1050.0,
                AutoScaleX = true,
                ScaleRatioX = 1.0,
                AutoScaleY = true,
                ScaleRatioY = 1.0,
                HookTypeName = "Stirrup/Tie Seismic - 135 deg."
            },
            B4 = new PedestalLrbStirrupConfig
            {
                Enabled = true,
                BarTypeName = "B4",
                ShapeName = "Rebar Shape 6",
                BarDiameter_mm = 19.1,
                Quantity = 2,
                Spacing_mm = 100.0,
                BottomOffset_mm = 45.0,
                OuterWidthX_mm = 435.1,
                OuterWidthY_mm = 1050.0,
                AutoScaleX = true,
                ScaleRatioX = 435.1 / 800.0,
                AutoScaleY = true,
                ScaleRatioY = 1.0,
                HookTypeName = "Stirrup/Tie Seismic - 135 deg."
            },
            B5 = new PedestalLrbStirrupConfig
            {
                Enabled = true,
                BarTypeName = "B5",
                ShapeName = "Rebar Shape 6",
                BarDiameter_mm = 19.1,
                Quantity = 2,
                Spacing_mm = 100.0,
                BottomOffset_mm = 25.0,
                OuterWidthX_mm = 800.0,
                OuterWidthY_mm = 276.1,
                AutoScaleX = true,
                ScaleRatioX = 1.0,
                AutoScaleY = true,
                ScaleRatioY = 276.1 / 1050.0,
                HookTypeName = "Stirrup/Tie - 135 deg."
            },
            Naming = new PedestalLrbNamingConfig()
        };
    }
}
