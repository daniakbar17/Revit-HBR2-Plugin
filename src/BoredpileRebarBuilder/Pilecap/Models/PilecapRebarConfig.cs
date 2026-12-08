using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.Pilecap.Models;

public sealed class TopTransversalConfig
{
    public bool Enabled { get; set; } = true;
    public string BarTypeName { get; set; } = "C1";
    public string ShapeName { get; set; } = "M_17";
    public double BarDiameter_mm { get; set; } = 15.9;
    public double Spacing_mm { get; set; } = 150.0;
}

public sealed class TopLongitudinalConfig
{
    public bool Enabled { get; set; } = true;
    public string SegmentABarTypeName { get; set; } = "C2a";
    public string SegmentBBarTypeName { get; set; } = "C2b";
    public string ShapeName { get; set; } = "M_17A";
    public string UnsplicedShapeName { get; set; } = "M_17";
    public double BarDiameter_mm { get; set; } = 15.9;
    public double Spacing_mm { get; set; } = 100.0;
    public bool AutoSpliceIfExceedsMaxBarLength { get; set; } = true;
    public double MaxBarLength_mm { get; set; } = 12000.0;
    public double LapLength_mm { get; set; } = 900.0;
    public double ShortSegmentOuterLength_mm { get; set; } = 2500.0;
}

public sealed class BottomLongitudinalConfig
{
    public bool Enabled { get; set; } = true;
    public string StraightBarTypeName { get; set; } = "C3a";
    public string StraightShapeName { get; set; } = "M_00";
    public string ShortSpliceBarTypeName { get; set; } = "C3b";
    public string LongSpliceBarTypeName { get; set; } = "C3c";
    public string SpliceShapeName { get; set; } = "M_17A";
    public double BarDiameter_mm { get; set; } = 32.3;
    public double Spacing_mm { get; set; } = 100.0;
    public double VerticalLegHeightFromBottom_mm { get; set; } = 1000.0;
    public double SpliceShortOuterLength_mm { get; set; } = 1530.0;
    public double SpliceLongOuterLength_mm { get; set; } = 11000.0;
    public bool AutoSpliceFallback { get; set; } = true;
    public double MaxBarLength_mm { get; set; } = 12000.0;
    public double LapLength_mm { get; set; } = 1280.0;
}

public sealed class BottomTransversalConfig
{
    public bool Enabled { get; set; } = true;
    public string BarTypeName { get; set; } = "C4";
    public string ShapeName { get; set; } = "M_17";
    public double BarDiameter_mm { get; set; } = 32.3;
    public double Spacing_mm { get; set; } = 150.0;
    public double LegTotalDim_mm { get; set; } = 840.0;
}

public sealed class SideSkinConfig
{
    public bool Enabled { get; set; } = true;
    public string EndBarTypeName { get; set; } = "C5";
    public string EndShapeName { get; set; } = "M_17";
    public string SideBarTypeName { get; set; } = "C5a";
    public string SideShapeName { get; set; } = "M_00";
    public double BarDiameter_mm { get; set; } = 15.9;
    public int CountPerFace { get; set; } = 7;
    public double C5YInsetFromOuterFace_mm { get; set; } = 96.8;
    public double C5LegIntoSpan_mm { get; set; } = 1478.2;
    public double C5ZBottom_mm { get; set; } = -2088.0;
    public double C5ZTop_mm { get; set; } = -287.0;
    public double C5aOverlapWithC5_mm { get; set; } = 975.0;
    public double C5aZBottom_mm { get; set; } = -2057.2;
    public double C5aZTop_mm { get; set; } = -315.5;
}

public sealed class ShearTieConfig
{
    public bool Enabled { get; set; } = true;
    public string BarTypeName { get; set; } = "C6";
    public string ShapeName { get; set; } = "M_T9";
    public double BarDiameter_mm { get; set; } = 15.9;
    public double SpacingX_mm { get; set; } = 300.0;
    public double SpacingY_mm { get; set; } = 300.0;
    public double RowEdgeMargin_mm { get; set; } = 450.0;
    public string StartHookTypeName { get; set; } = "Stirrup/Tie Seismic - 135 deg.";
    public string EndHookTypeName { get; set; } = "Stirrup/Tie - 90 deg.";
    public bool AutoCutoutAroundPilesAndPier { get; set; } = true;
    public double PileClearance_mm { get; set; } = 50.0;
    public double PierClearance_mm { get; set; } = 100.0;
    public bool ExcludeBeyondOuterPiles { get; set; } = true;
}

public sealed class ChairRowConfig
{
    public string Name { get; set; } = string.Empty;
    public double YCenter_mm { get; set; }
    public double XSpan_mm { get; set; }
    public int Count { get; set; }
}

public sealed class SupportChairConfig
{
    public bool Enabled { get; set; } = true;
    public string BarTypeName { get; set; } = "C7";
    public string ShapeName { get; set; } = "M_26";
    public double BarDiameter_mm { get; set; } = 25.4;
    public double BottomOffset_mm { get; set; } = 25.0;
    public double TopCover_mm { get; set; } = 75.0;
    public double TopFlatDimD_mm { get; set; } = 500.0;
    public string HookTypeName { get; set; } = "Standard - 90 deg.";
    public List<ChairRowConfig> Rows { get; set; } = new();
}

public sealed class PilecapNamingConfig
{
    public string CommentTagPrefix { get; set; } = "PCBuilder:";
    public bool ReplaceExistingBuilderBars { get; set; } = true;
    public string ScheduleMark { get; set; } = string.Empty;
    public bool SetPartitionFromHostName { get; set; } = true;
    public bool SetUnobscuredInActive3D { get; set; } = true;
    public bool Create3DColorFilters { get; set; } = true;
}

/// <summary>
/// Full parametric rebar configuration for a rectangular pilecap.
/// </summary>
public sealed class PilecapRebarConfig
{
    public string PresetName { get; set; } = "HBR2-Pilecap-P147S";
    public bool UseHostCovers { get; set; } = true;
    public double CoverTop_mm { get; set; } = 75.0;
    public double CoverBot_mm { get; set; } = 75.0;
    public double CoverSide_mm { get; set; } = 75.0;
    public bool AutoTransferMissingStandards { get; set; } = true;
    public string StandardTemplateRvtPath { get; set; } =
        @"D:\HARBOUR ROAD 2\DATA BIM\LOD 350\Tulangan Selatan\Struktur Dimensi P147.S Tulangan TPLT 2.rvt";

    public TopTransversalConfig TopTransversal { get; set; } = new();
    public TopLongitudinalConfig TopLongitudinal { get; set; } = new();
    public BottomLongitudinalConfig BottomLongitudinal { get; set; } = new();
    public BottomTransversalConfig BottomTransversal { get; set; } = new();
    public SideSkinConfig SideSkin { get; set; } = new();
    public ShearTieConfig ShearTie { get; set; } = new();
    public SupportChairConfig SupportChair { get; set; } = new();
    public PilecapNamingConfig Naming { get; set; } = new();
    public Dictionary<string, RebarMarkConfig> MarkConfigs { get; set; } = CreateDefaultMarkConfigs();

    public static Dictionary<string, RebarMarkConfig> CreateDefaultMarkConfigs()
    {
        return new Dictionary<string, RebarMarkConfig>(StringComparer.OrdinalIgnoreCase)
        {
            ["C1"]  = new() { Mark = "C1",  ColorR = 230, ColorG = 57,  ColorB = 70,  Description = "Tulangan atas transversal" },
            ["C2a"] = new() { Mark = "C2a", ColorR = 244, ColorG = 162, ColorB = 97,  Description = "Tulangan atas longitudinal segmen A" },
            ["C2b"] = new() { Mark = "C2b", ColorR = 233, ColorG = 196, ColorB = 106, Description = "Tulangan atas longitudinal segmen B" },
            ["C3a"] = new() { Mark = "C3a", ColorR = 42,  ColorG = 157, ColorB = 143, Description = "Tulangan bawah longitudinal menerus" },
            ["C3b"] = new() { Mark = "C3b", ColorR = 38,  ColorG = 70,  ColorB = 83,  Description = "Tulangan bawah longitudinal splice pendek" },
            ["C3c"] = new() { Mark = "C3c", ColorR = 69,  ColorG = 123, ColorB = 157, Description = "Tulangan bawah longitudinal splice panjang" },
            ["C4"]  = new() { Mark = "C4",  ColorR = 29,  ColorG = 53,  ColorB = 87,  Description = "Tulangan bawah transversal" },
            ["C5"]  = new() { Mark = "C5",  ColorR = 168, ColorG = 218, ColorB = 220, Description = "Tulangan pinggang sisi pendek" },
            ["C5a"] = new() { Mark = "C5a", ColorR = 109, ColorG = 89,  ColorB = 122, Description = "Tulangan pinggang sisi panjang" },
            ["C6"]  = new() { Mark = "C6",  ColorR = 181, ColorG = 101, ColorB = 118, Description = "Tulangan geser (shear tie)" },
            ["C7"]  = new() { Mark = "C7",  ColorR = 82,  ColorG = 183, ColorB = 136, Description = "Tulangan cakar ayam (support chair)" },
        };
    }

    /// <summary>
    /// Exact verified configuration matching Pilecap-P147S (45 sets / 1,020 bars).
    /// </summary>
    public static PilecapRebarConfig CreateHbr2P147SDefault()
    {
        return new PilecapRebarConfig
        {
            PresetName = "HBR2-Pilecap-P147S",
            UseHostCovers = true,
            CoverTop_mm = 75.0,
            CoverBot_mm = 75.0,
            CoverSide_mm = 75.0,
            TopTransversal = new TopTransversalConfig
            {
                Enabled = true,
                BarTypeName = "C1",
                ShapeName = "M_17",
                BarDiameter_mm = 15.9,
                Spacing_mm = 150.0
            },
            TopLongitudinal = new TopLongitudinalConfig
            {
                Enabled = true,
                SegmentABarTypeName = "C2a",
                SegmentBBarTypeName = "C2b",
                ShapeName = "M_17A",
                UnsplicedShapeName = "M_17",
                BarDiameter_mm = 15.9,
                Spacing_mm = 100.0,
                AutoSpliceIfExceedsMaxBarLength = true,
                MaxBarLength_mm = 12000.0,
                LapLength_mm = 900.0,
                ShortSegmentOuterLength_mm = 2500.0
            },
            BottomLongitudinal = new BottomLongitudinalConfig
            {
                Enabled = true,
                StraightBarTypeName = "C3a",
                StraightShapeName = "M_00",
                ShortSpliceBarTypeName = "C3b",
                LongSpliceBarTypeName = "C3c",
                SpliceShapeName = "M_17A",
                BarDiameter_mm = 32.3,
                Spacing_mm = 100.0,
                VerticalLegHeightFromBottom_mm = 1000.0,
                SpliceShortOuterLength_mm = 1530.0,
                SpliceLongOuterLength_mm = 11000.0,
                AutoSpliceFallback = true,
                MaxBarLength_mm = 12000.0,
                LapLength_mm = 1280.0
            },
            BottomTransversal = new BottomTransversalConfig
            {
                Enabled = true,
                BarTypeName = "C4",
                ShapeName = "M_17",
                BarDiameter_mm = 32.3,
                Spacing_mm = 150.0,
                LegTotalDim_mm = 840.0
            },
            SideSkin = new SideSkinConfig
            {
                Enabled = true,
                EndBarTypeName = "C5",
                EndShapeName = "M_17",
                SideBarTypeName = "C5a",
                SideShapeName = "M_00",
                BarDiameter_mm = 15.9,
                CountPerFace = 7,
                C5YInsetFromOuterFace_mm = 96.8,
                C5LegIntoSpan_mm = 1478.2,
                C5ZBottom_mm = -2088.0,
                C5ZTop_mm = -287.0,
                C5aOverlapWithC5_mm = 975.0,
                C5aZBottom_mm = -2057.2,
                C5aZTop_mm = -315.5
            },
            ShearTie = new ShearTieConfig
            {
                Enabled = true,
                BarTypeName = "C6",
                ShapeName = "M_T9",
                BarDiameter_mm = 15.9,
                SpacingX_mm = 300.0,
                SpacingY_mm = 300.0,
                RowEdgeMargin_mm = 450.0,
                StartHookTypeName = "Stirrup/Tie Seismic - 135 deg.",
                EndHookTypeName = "Stirrup/Tie - 90 deg.",
                AutoCutoutAroundPilesAndPier = true,
                PileClearance_mm = 50.0,
                PierClearance_mm = 100.0,
                ExcludeBeyondOuterPiles = true
            },
            SupportChair = new SupportChairConfig
            {
                Enabled = true,
                BarTypeName = "C7",
                ShapeName = "M_26",
                BarDiameter_mm = 25.4,
                BottomOffset_mm = 25.0,
                TopCover_mm = 75.0,
                TopFlatDimD_mm = 500.0,
                HookTypeName = "Standard - 90 deg.",
                Rows = new List<ChairRowConfig>
                {
                    new() { Name = "Inner-S", YCenter_mm = -2885.0, XSpan_mm = 4561.3, Count = 3 },
                    new() { Name = "Inner-N", YCenter_mm =  2885.0, XSpan_mm = 4561.3, Count = 3 },
                    new() { Name = "Outer-S", YCenter_mm = -4480.0, XSpan_mm = 1879.4, Count = 2 },
                    new() { Name = "Outer-N", YCenter_mm =  4480.0, XSpan_mm = 1879.4, Count = 2 }
                }
            },
            Naming = new PilecapNamingConfig
            {
                CommentTagPrefix = "PCBuilder:",
                ReplaceExistingBuilderBars = true,
                ScheduleMark = string.Empty,
                SetPartitionFromHostName = true,
                SetUnobscuredInActive3D = true
            }
        };
    }

    public PilecapRebarConfig Clone()
    {
        return new PilecapRebarConfig
        {
            PresetName = PresetName,
            UseHostCovers = UseHostCovers,
            CoverTop_mm = CoverTop_mm,
            CoverBot_mm = CoverBot_mm,
            CoverSide_mm = CoverSide_mm,
            TopTransversal = new TopTransversalConfig
            {
                Enabled = TopTransversal.Enabled,
                BarTypeName = TopTransversal.BarTypeName,
                ShapeName = TopTransversal.ShapeName,
                BarDiameter_mm = TopTransversal.BarDiameter_mm,
                Spacing_mm = TopTransversal.Spacing_mm
            },
            TopLongitudinal = new TopLongitudinalConfig
            {
                Enabled = TopLongitudinal.Enabled,
                SegmentABarTypeName = TopLongitudinal.SegmentABarTypeName,
                SegmentBBarTypeName = TopLongitudinal.SegmentBBarTypeName,
                ShapeName = TopLongitudinal.ShapeName,
                UnsplicedShapeName = TopLongitudinal.UnsplicedShapeName,
                BarDiameter_mm = TopLongitudinal.BarDiameter_mm,
                Spacing_mm = TopLongitudinal.Spacing_mm,
                AutoSpliceIfExceedsMaxBarLength = TopLongitudinal.AutoSpliceIfExceedsMaxBarLength,
                MaxBarLength_mm = TopLongitudinal.MaxBarLength_mm,
                LapLength_mm = TopLongitudinal.LapLength_mm,
                ShortSegmentOuterLength_mm = TopLongitudinal.ShortSegmentOuterLength_mm
            },
            BottomLongitudinal = new BottomLongitudinalConfig
            {
                Enabled = BottomLongitudinal.Enabled,
                StraightBarTypeName = BottomLongitudinal.StraightBarTypeName,
                StraightShapeName = BottomLongitudinal.StraightShapeName,
                ShortSpliceBarTypeName = BottomLongitudinal.ShortSpliceBarTypeName,
                LongSpliceBarTypeName = BottomLongitudinal.LongSpliceBarTypeName,
                SpliceShapeName = BottomLongitudinal.SpliceShapeName,
                BarDiameter_mm = BottomLongitudinal.BarDiameter_mm,
                Spacing_mm = BottomLongitudinal.Spacing_mm,
                VerticalLegHeightFromBottom_mm = BottomLongitudinal.VerticalLegHeightFromBottom_mm,
                SpliceShortOuterLength_mm = BottomLongitudinal.SpliceShortOuterLength_mm,
                SpliceLongOuterLength_mm = BottomLongitudinal.SpliceLongOuterLength_mm,
                AutoSpliceFallback = BottomLongitudinal.AutoSpliceFallback,
                MaxBarLength_mm = BottomLongitudinal.MaxBarLength_mm,
                LapLength_mm = BottomLongitudinal.LapLength_mm
            },
            BottomTransversal = new BottomTransversalConfig
            {
                Enabled = BottomTransversal.Enabled,
                BarTypeName = BottomTransversal.BarTypeName,
                ShapeName = BottomTransversal.ShapeName,
                BarDiameter_mm = BottomTransversal.BarDiameter_mm,
                Spacing_mm = BottomTransversal.Spacing_mm,
                LegTotalDim_mm = BottomTransversal.LegTotalDim_mm
            },
            SideSkin = new SideSkinConfig
            {
                Enabled = SideSkin.Enabled,
                EndBarTypeName = SideSkin.EndBarTypeName,
                EndShapeName = SideSkin.EndShapeName,
                SideBarTypeName = SideSkin.SideBarTypeName,
                SideShapeName = SideSkin.SideShapeName,
                BarDiameter_mm = SideSkin.BarDiameter_mm,
                CountPerFace = SideSkin.CountPerFace,
                C5YInsetFromOuterFace_mm = SideSkin.C5YInsetFromOuterFace_mm,
                C5LegIntoSpan_mm = SideSkin.C5LegIntoSpan_mm,
                C5ZBottom_mm = SideSkin.C5ZBottom_mm,
                C5ZTop_mm = SideSkin.C5ZTop_mm,
                C5aOverlapWithC5_mm = SideSkin.C5aOverlapWithC5_mm,
                C5aZBottom_mm = SideSkin.C5aZBottom_mm,
                C5aZTop_mm = SideSkin.C5aZTop_mm
            },
            ShearTie = new ShearTieConfig
            {
                Enabled = ShearTie.Enabled,
                BarTypeName = ShearTie.BarTypeName,
                ShapeName = ShearTie.ShapeName,
                BarDiameter_mm = ShearTie.BarDiameter_mm,
                SpacingX_mm = ShearTie.SpacingX_mm,
                SpacingY_mm = ShearTie.SpacingY_mm,
                RowEdgeMargin_mm = ShearTie.RowEdgeMargin_mm,
                StartHookTypeName = ShearTie.StartHookTypeName,
                EndHookTypeName = ShearTie.EndHookTypeName,
                AutoCutoutAroundPilesAndPier = ShearTie.AutoCutoutAroundPilesAndPier,
                PileClearance_mm = ShearTie.PileClearance_mm,
                PierClearance_mm = ShearTie.PierClearance_mm,
                ExcludeBeyondOuterPiles = ShearTie.ExcludeBeyondOuterPiles
            },
            SupportChair = new SupportChairConfig
            {
                Enabled = SupportChair.Enabled,
                BarTypeName = SupportChair.BarTypeName,
                ShapeName = SupportChair.ShapeName,
                BarDiameter_mm = SupportChair.BarDiameter_mm,
                BottomOffset_mm = SupportChair.BottomOffset_mm,
                TopCover_mm = SupportChair.TopCover_mm,
                TopFlatDimD_mm = SupportChair.TopFlatDimD_mm,
                HookTypeName = SupportChair.HookTypeName,
                Rows = SupportChair.Rows.Select(r => new ChairRowConfig
                {
                    Name = r.Name,
                    YCenter_mm = r.YCenter_mm,
                    XSpan_mm = r.XSpan_mm,
                    Count = r.Count
                }).ToList()
            },
            Naming = new PilecapNamingConfig
            {
                CommentTagPrefix = Naming.CommentTagPrefix,
                ReplaceExistingBuilderBars = Naming.ReplaceExistingBuilderBars,
                ScheduleMark = Naming.ScheduleMark,
                SetPartitionFromHostName = Naming.SetPartitionFromHostName,
                SetUnobscuredInActive3D = Naming.SetUnobscuredInActive3D,
                Create3DColorFilters = Naming.Create3DColorFilters
            },
            MarkConfigs = RebarMarkConfig.CloneMap(MarkConfigs)
        };
    }
}
