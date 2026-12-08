namespace BoredpileRebarBuilder.Models;

public enum LongitudinalSegmentationMode
{
    CustomSchedule,
    AutoSplitByStockLength
}

public enum TopDowelPlacementMode
{
    AdjacentToMainBar,
    MidwayBetweenMainBars
}

public sealed class LongitudinalSegmentSpec
{
    public int SegmentIndex { get; set; }
    public string BarTypeName { get; set; } = "B1";
    /// <summary>Nominal bar length in mm. If 0 on the last segment, extends automatically to ZTop + ProtrusionLength_mm.</summary>
    public double Length_mm { get; set; } = 12000.0;
    /// <summary>Optional stagger shorter length for odd bars (mm). When 0, no stagger on this segment.</summary>
    public double OddBarLength_mm { get; set; } = 0.0;
    /// <summary>Whether to apply tangential contact splice shift (+dTheta) on this segment.</summary>
    public bool ApplyTangentialShift { get; set; }
    /// <summary>Whether to auto-place a B2d splice confinement spiral at the bottom of this segment.</summary>
    public bool PlaceSpliceSpiralAtStart { get; set; }
}

public sealed class LongitudinalConfig
{
    public int BarCount { get; set; } = 16;
    public double StartAngle_deg { get; set; } = 0.0;
    public double BarDiameter_mm { get; set; } = 32.3;
    public double SpliceShiftDiameter_mm { get; set; } = 32.0;
    public double SpiralAllowance_mm { get; set; } = 16.0;
    public double LapLength_mm { get; set; } = 1600.0;
    public double MaxStockLength_mm { get; set; } = 12000.0;
    public double ProtrusionAboveTop_mm { get; set; } = 1600.0;
    public string ShapeName { get; set; } = "M_00";
    public string BottomBarTypeName { get; set; } = "B1a";
    public string TopBarTypeName { get; set; } = "B1";
    public double BottomTypeZoneHeight_mm { get; set; } = 20000.0;
    public bool EnableTopStagger50Percent { get; set; } = true;
    public LongitudinalSegmentationMode SegmentationMode { get; set; } = LongitudinalSegmentationMode.CustomSchedule;
    public List<LongitudinalSegmentSpec> CustomSegments { get; set; } = new();
}

public sealed class SpiralZoneSpec
{
    public string ZoneName { get; set; } = "Top";
    public string BarTypeName { get; set; } = "B2";
    public double BarDiameter_mm { get; set; } = 19.1;
    /// <summary>Zone height in mm. If &lt;= 0, takes remaining height to bottom of pile.</summary>
    public double Height_mm { get; set; } = 5200.0;
    public double Pitch_mm { get; set; } = 70.0;
    public int BaseFinishingTurns { get; set; } = 0;
    public int TopFinishingTurns { get; set; } = 0;
}

public sealed class SpliceSpiralConfig
{
    public bool Enabled { get; set; } = true;
    public string BarTypeName { get; set; } = "B2d";
    public double BarDiameter_mm { get; set; } = 15.9;
    public string ShapeName { get; set; } = "M_SP";
    public double Height_mm { get; set; } = 750.0;
    public double Pitch_mm { get; set; } = 250.0;
}

public sealed class StiffenerRingConfig
{
    public bool Enabled { get; set; } = true;
    public string BarTypeName { get; set; } = "B3";
    public double BarDiameter_mm { get; set; } = 15.9;
    public string ShapeName { get; set; } = "M_T3";
    public double OverlapArcLengthA_mm { get; set; } = 1283.0;
    public double Spacing_mm { get; set; } = 3000.0;
    public double BottomOffsetFromPileBottom_mm { get; set; } = 1938.0;
    public double TopOffsetBelowPileTop_mm { get; set; } = 48.0;
}

public sealed class TopDowelConfig
{
    public bool Enabled { get; set; } = true;
    public string BarTypeName { get; set; } = "B5";
    public double BarDiameter_mm { get; set; } = 19.1;
    public string ShapeName { get; set; } = "M_T10";
    public string EndHookTypeName { get; set; } = "Standard - 180 deg.";
    public bool HookPointsInward { get; set; } = true;
    public double HeightAbovePileTop_mm { get; set; } = 2100.0;
    public double StartOffsetFromPileTop_mm { get; set; } = 0.0;
    public TopDowelPlacementMode PlacementMode { get; set; } = TopDowelPlacementMode.AdjacentToMainBar;
    public double ExtraClearance_mm { get; set; } = 0.0;
}

public sealed class PdaTestConfig
{
    public bool Enabled { get; set; } = false;

    // B1b: Extra vertical longitudinal bars at PDA test head
    public bool EnableExtraMainBars { get; set; } = true;
    public string ExtraMainBarTypeName { get; set; } = "B1b";
    public double ExtraMainBarDiameter_mm { get; set; } = 32.3;
    public string ExtraMainBarShapeName { get; set; } = "M_00";
    public double ExtraMainBarLength_mm { get; set; } = 2900.0;
    public double ExtraMainBarTopAbovePileTop_mm { get; set; } = 1850.0;

    // B2c: Extra spiral at PDA test head
    public bool EnableHeadSpiral { get; set; } = true;
    public string HeadSpiralBarTypeName { get; set; } = "B2c";
    public double HeadSpiralBarDiameter_mm { get; set; } = 15.9;
    public string HeadSpiralShapeName { get; set; } = "M_SP";
    public double HeadSpiralHeight_mm { get; set; } = 2975.0;
    public double HeadSpiralPitch_mm { get; set; } = 250.0;
    public double HeadSpiralTopAbovePileTop_mm { get; set; } = 1850.0;

    // B3: Main stiffener extension + tight head rings
    public double MainStiffenerTopExtensionAbovePileTop_mm { get; set; } = 1000.0;
    public bool EnableHeadStiffenerRings { get; set; } = true;
    public string HeadStiffenerBarTypeName { get; set; } = "B3";
    public string HeadStiffenerShapeName { get; set; } = "M_T3";
    public int HeadStiffenerCount { get; set; } = 3;
    public double HeadStiffenerSpacing_mm { get; set; } = 50.0;
    public double HeadStiffenerTopAbovePileTop_mm { get; set; } = 1824.0;

    // B6: 2-way top impact head mesh (M_02 with 90 deg hooks down)
    public bool EnableHeadMesh { get; set; } = true;
    public string HeadMeshBarTypeName { get; set; } = "B6";
    public double HeadMeshBarDiameter_mm { get; set; } = 19.1;
    public string HeadMeshShapeName { get; set; } = "M_02";
    public string HeadMeshHookTypeName { get; set; } = "Standard - 90 deg.";
    public double HeadMeshSpacing_mm { get; set; } = 150.0;
    public double HeadMeshArraySpan_mm { get; set; } = 1500.0;
    public double HeadMeshTopAbovePileTop_mm { get; set; } = 1850.0;
    public double HeadMeshLayerStep_mm { get; set; } = 15.9;
}

public sealed class NamingVisibilityConfig
{
    public string CommentTagPrefix { get; set; } = "BPBuilder:";
    public string ScheduleMark { get; set; } = "1";
    public bool SetPartitionFromHostName { get; set; } = false;
    public bool SetUnobscuredInActive3D { get; set; } = true;
    public bool ReplaceExistingBuilderBars { get; set; } = true;
    public bool Create3DColorFilters { get; set; } = true;
}

public sealed class RebarConfig
{
    public string PresetName { get; set; } = "HBR2-Dia1800-P147S";
    public double CoverSideOverride_mm { get; set; } = 75.0;
    public double CoverBotOverride_mm { get; set; } = 75.0;
    public bool UseHostCoverParameters { get; set; } = true;
    public string SpiralShapeName { get; set; } = "M_SP";
    public bool AutoTransferMissingStandards { get; set; } = true;
    public string StandardTemplateRvtPath { get; set; } =
        @"D:\HARBOUR ROAD 2\DATA BIM\LOD 350\Tulangan Selatan\Struktur Dimensi P147.S Tulangan TPLT 2.rvt";

    public LongitudinalConfig Longitudinal { get; set; } = new();
    public List<SpiralZoneSpec> SpiralZonesFromTop { get; set; } = new();
    public SpliceSpiralConfig SpliceSpiral { get; set; } = new();
    public StiffenerRingConfig StiffenerRing { get; set; } = new();
    public TopDowelConfig TopDowel { get; set; } = new();
    public PdaTestConfig PdaTest { get; set; } = new();
    public NamingVisibilityConfig Naming { get; set; } = new();
    public Dictionary<string, RebarMarkConfig> MarkConfigs { get; set; } = CreateDefaultMarkConfigs();

    public static Dictionary<string, RebarMarkConfig> CreateDefaultMarkConfigs()
    {
        return new Dictionary<string, RebarMarkConfig>(StringComparer.OrdinalIgnoreCase)
        {
            ["B1a"] = new() { Mark = "B1a", ColorR = 230, ColorG = 57,  ColorB = 70,  Description = "Tulangan utama bawah (Seg 1-2)" },
            ["B1"]  = new() { Mark = "B1",  ColorR = 244, ColorG = 162, ColorB = 97,  Description = "Tulangan utama atas (Seg 3-6)" },
            ["B1b"] = new() { Mark = "B1b", ColorR = 233, ColorG = 196, ColorB = 106, Description = "Tulangan utama kepala PDA" },
            ["B2"]  = new() { Mark = "B2",  ColorR = 42,  ColorG = 157, ColorB = 143, Description = "Spiral utama zona atas (confinement)" },
            ["B2a"] = new() { Mark = "B2a", ColorR = 38,  ColorG = 70,  ColorB = 83,  Description = "Spiral utama zona tengah" },
            ["B2b"] = new() { Mark = "B2b", ColorR = 69,  ColorG = 123, ColorB = 157, Description = "Spiral utama zona bawah" },
            ["B2c"] = new() { Mark = "B2c", ColorR = 29,  ColorG = 53,  ColorB = 87,  Description = "Spiral kepala PDA" },
            ["B2d"] = new() { Mark = "B2d", ColorR = 168, ColorG = 218, ColorB = 220, Description = "Spiral sambungan (splice)" },
            ["B3"]  = new() { Mark = "B3",  ColorR = 109, ColorG = 89,  ColorB = 122, Description = "Ring pengaku (stiffener)" },
            ["B5"]  = new() { Mark = "B5",  ColorR = 181, ColorG = 101, ColorB = 118, Description = "Stek dowel atas (hook 180°)" },
            ["B6"]  = new() { Mark = "B6",  ColorR = 82,  ColorG = 183, ColorB = 136, Description = "Jaring kepala tumbuk PDA (2 arah)" },
        };
    }

    /// <summary>
    /// Exact verified configuration matching Boredpile-P147S-BP3 / BP1 (119 sets, 135 bars).
    /// </summary>
    public static RebarConfig CreateHbr2Dia1800Default()
    {
        return new RebarConfig
        {
            PresetName = "HBR2-Dia1800-P147S",
            CoverSideOverride_mm = 75.0,
            CoverBotOverride_mm = 75.0,
            UseHostCoverParameters = true,
            SpiralShapeName = "M_SP",
            Longitudinal = new LongitudinalConfig
            {
                BarCount = 16,
                StartAngle_deg = 0.0,
                BarDiameter_mm = 32.3,
                SpliceShiftDiameter_mm = 32.0,
                SpiralAllowance_mm = 16.0,
                LapLength_mm = 1600.0,
                MaxStockLength_mm = 12000.0,
                ProtrusionAboveTop_mm = 1600.0,
                ShapeName = "M_00",
                BottomBarTypeName = "B1a",
                TopBarTypeName = "B1",
                BottomTypeZoneHeight_mm = 19000.0,
                EnableTopStagger50Percent = true,
                SegmentationMode = LongitudinalSegmentationMode.CustomSchedule,
                CustomSegments = new List<LongitudinalSegmentSpec>
                {
                    new() { SegmentIndex = 1, BarTypeName = "B1a", Length_mm = 8500.0,  ApplyTangentialShift = false, PlaceSpliceSpiralAtStart = false },
                    new() { SegmentIndex = 2, BarTypeName = "B1a", Length_mm = 12000.0, ApplyTangentialShift = true,  PlaceSpliceSpiralAtStart = false },
                    new() { SegmentIndex = 3, BarTypeName = "B1",  Length_mm = 6000.0,  ApplyTangentialShift = false, PlaceSpliceSpiralAtStart = true  },
                    new() { SegmentIndex = 4, BarTypeName = "B1",  Length_mm = 12000.0, ApplyTangentialShift = true,  PlaceSpliceSpiralAtStart = true  },
                    new() { SegmentIndex = 5, BarTypeName = "B1",  Length_mm = 12000.0, OddBarLength_mm = 10400.0, ApplyTangentialShift = false, PlaceSpliceSpiralAtStart = false },
                    new() { SegmentIndex = 6, BarTypeName = "B1",  Length_mm = 0.0,     ApplyTangentialShift = true,  PlaceSpliceSpiralAtStart = true  }
                }
            },
            SpiralZonesFromTop = new List<SpiralZoneSpec>
            {
                new() { ZoneName = "Zona Atas (Confinement)", BarTypeName = "B2",  BarDiameter_mm = 19.1, Height_mm = 5200.0,  Pitch_mm = 70.0  },
                new() { ZoneName = "Zona Tengah",             BarTypeName = "B2a", BarDiameter_mm = 15.9, Height_mm = 29325.0, Pitch_mm = 200.0 },
                new() { ZoneName = "Zona Bawah",              BarTypeName = "B2b", BarDiameter_mm = 15.9, Height_mm = 0.0,     Pitch_mm = 250.0 }
            },
            SpliceSpiral = new SpliceSpiralConfig
            {
                Enabled = true,
                BarTypeName = "B2d",
                BarDiameter_mm = 15.9,
                ShapeName = "M_SP",
                Height_mm = 750.0,
                Pitch_mm = 250.0
            },
            StiffenerRing = new StiffenerRingConfig
            {
                Enabled = true,
                BarTypeName = "B3",
                BarDiameter_mm = 15.9,
                ShapeName = "M_T3",
                OverlapArcLengthA_mm = 1283.0,
                Spacing_mm = 3000.0,
                BottomOffsetFromPileBottom_mm = 1938.0,
                TopOffsetBelowPileTop_mm = 48.0
            },
            TopDowel = new TopDowelConfig
            {
                Enabled = true,
                BarTypeName = "B5",
                BarDiameter_mm = 19.1,
                ShapeName = "M_T10",
                EndHookTypeName = "Standard - 180 deg.",
                HookPointsInward = true,
                HeightAbovePileTop_mm = 2100.0,
                StartOffsetFromPileTop_mm = 0.0,
                PlacementMode = TopDowelPlacementMode.AdjacentToMainBar,
                ExtraClearance_mm = 0.0
            },
            Naming = new NamingVisibilityConfig
            {
                CommentTagPrefix = "BPBuilder:",
                ScheduleMark = "1",
                SetPartitionFromHostName = false,
                SetUnobscuredInActive3D = true,
                ReplaceExistingBuilderBars = true
            }
        };
    }

    /// <summary>
    /// Exact verified PDA Test configuration matching Boredpile-P147S-BP3 PDA version
    /// (adds B1b x16, B2c x1, extended B3 18 rings + 3 head rings @50mm, and B6 2-way head mesh 2x11 bars).
    /// </summary>
    public static RebarConfig CreateHbr2Dia1800PdaDefault()
    {
        RebarConfig cfg = CreateHbr2Dia1800Default();
        cfg.PresetName = "HBR2-Dia1800-P147S-PDA";
        cfg.PdaTest = new PdaTestConfig
        {
            Enabled = true,
            EnableExtraMainBars = true,
            ExtraMainBarTypeName = "B1b",
            ExtraMainBarDiameter_mm = 32.3,
            ExtraMainBarShapeName = "M_00",
            ExtraMainBarLength_mm = 2900.0,
            ExtraMainBarTopAbovePileTop_mm = 1850.0,
            EnableHeadSpiral = true,
            HeadSpiralBarTypeName = "B2c",
            HeadSpiralBarDiameter_mm = 15.9,
            HeadSpiralShapeName = "M_SP",
            HeadSpiralHeight_mm = 2975.0,
            HeadSpiralPitch_mm = 250.0,
            HeadSpiralTopAbovePileTop_mm = 1850.0,
            MainStiffenerTopExtensionAbovePileTop_mm = 1000.0,
            EnableHeadStiffenerRings = true,
            HeadStiffenerBarTypeName = "B3",
            HeadStiffenerShapeName = "M_T3",
            HeadStiffenerCount = 3,
            HeadStiffenerSpacing_mm = 50.0,
            HeadStiffenerTopAbovePileTop_mm = 1824.0,
            EnableHeadMesh = true,
            HeadMeshBarTypeName = "B6",
            HeadMeshBarDiameter_mm = 19.1,
            HeadMeshShapeName = "M_02",
            HeadMeshHookTypeName = "Standard - 90 deg.",
            HeadMeshSpacing_mm = 150.0,
            HeadMeshArraySpan_mm = 1500.0,
            HeadMeshTopAbovePileTop_mm = 1850.0,
            HeadMeshLayerStep_mm = 15.9
        };
        return cfg;
    }
}
