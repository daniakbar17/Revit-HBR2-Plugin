using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.Column.Models;

public sealed class ShortFaceBarTypesConfig
{
    public string Tier1 { get; set; } = "P1a";
    public string Tier2 { get; set; } = "P1a-1";
    public string Tier3 { get; set; } = "P1a-2";

    public ShortFaceBarTypesConfig Clone()
    {
        return new ShortFaceBarTypesConfig
        {
            Tier1 = Tier1,
            Tier2 = Tier2,
            Tier3 = Tier3
        };
    }
}

public sealed class ColumnLongitudinalConfig
{
    public bool Enabled { get; set; } = true;
    public double BarDiameter_mm { get; set; } = 32.3;
    public string StarterShapeName { get; set; } = "M_17A";
    public string StraightShapeName { get; set; } = "M_00";

    public string LongFaceBarTypeName { get; set; } = "P2a";
    public double LongFaceSpacing_mm { get; set; } = 100.0;

    public ShortFaceBarTypesConfig ShortFacePosYBarTypes { get; set; } = new()
    {
        Tier1 = "P1a",
        Tier2 = "P1a-1",
        Tier3 = "P1a-2"
    };

    public ShortFaceBarTypesConfig ShortFaceNegYBarTypes { get; set; } = new()
    {
        Tier1 = "P1b",
        Tier2 = "P1b-1",
        Tier3 = "P1b-2"
    };

    public double ShortFaceSpacing_mm { get; set; } = 105.0;

    public double BottomEmbedmentLong_mm { get; set; } = 2361.2;
    public double BottomEmbedmentShort_mm { get; set; } = 2342.5;
    public double BottomFootOuterLength_mm { get; set; } = 500.0;

    public double StarterTopZ_mm { get; set; } = 1615.0;
    public double MidTierLength_mm { get; set; } = 12039.5;
    public double LapLength_mm { get; set; } = 1615.0;
    public double TopProtrusionAboveColumn_mm { get; set; } = 2400.0;
    public double MaxStockLength_mm { get; set; } = 12050.0;

    public bool UseDetectedPilecapForEmbedment { get; set; } = false;
    public double PilecapBottomClearance_mm { get; set; } = 138.8;
    public bool UseDetectedPierheadForTop { get; set; } = false;
    public double PierheadTopClearance_mm { get; set; } = 100.0;

    public double ContactSpliceShift_mm { get; set; } = 32.3;

    public ColumnLongitudinalConfig Clone()
    {
        return new ColumnLongitudinalConfig
        {
            Enabled = Enabled,
            BarDiameter_mm = BarDiameter_mm,
            StarterShapeName = StarterShapeName,
            StraightShapeName = StraightShapeName,
            LongFaceBarTypeName = LongFaceBarTypeName,
            LongFaceSpacing_mm = LongFaceSpacing_mm,
            ShortFacePosYBarTypes = ShortFacePosYBarTypes.Clone(),
            ShortFaceNegYBarTypes = ShortFaceNegYBarTypes.Clone(),
            ShortFaceSpacing_mm = ShortFaceSpacing_mm,
            BottomEmbedmentLong_mm = BottomEmbedmentLong_mm,
            BottomEmbedmentShort_mm = BottomEmbedmentShort_mm,
            BottomFootOuterLength_mm = BottomFootOuterLength_mm,
            StarterTopZ_mm = StarterTopZ_mm,
            MidTierLength_mm = MidTierLength_mm,
            LapLength_mm = LapLength_mm,
            TopProtrusionAboveColumn_mm = TopProtrusionAboveColumn_mm,
            MaxStockLength_mm = MaxStockLength_mm,
            UseDetectedPilecapForEmbedment = UseDetectedPilecapForEmbedment,
            PilecapBottomClearance_mm = PilecapBottomClearance_mm,
            UseDetectedPierheadForTop = UseDetectedPierheadForTop,
            PierheadTopClearance_mm = PierheadTopClearance_mm,
            ContactSpliceShift_mm = ContactSpliceShift_mm
        };
    }
}

public sealed class TransverseZoneConfig
{
    public bool Enabled { get; set; } = true;
    public double Spacing_mm { get; set; } = 100.0;

    public bool HoopEnabled { get; set; } = true;
    public string HoopBarTypeName { get; set; } = "P3";
    public string HoopShapeName { get; set; } = "Rebar Shape 10";
    public double HoopLegOuterLength_mm { get; set; } = 1500.0;
    public string HoopHookTypeName { get; set; } = "Stirrup/Tie Seismic - 135 deg.";

    public bool CrossTieYEnabled { get; set; } = true;
    public string CrossTieYBarTypeName { get; set; } = "P4";
    public string CrossTieYShapeName { get; set; } = "M_T9";
    public int CrossTieYCount { get; set; } = 8;

    public bool CrossTieXEnabled { get; set; } = true;
    public string CrossTieXBarTypeName { get; set; } = "P5";
    public string CrossTieXShapeName { get; set; } = "M_T9";
    public int CrossTieXCount { get; set; } = 8;

    public string CrossTieStartHookTypeName { get; set; } = "Stirrup/Tie Seismic - 135 deg.";
    public string CrossTieEndHookTypeName { get; set; } = "Stirrup/Tie - 90 deg.";
    public bool OverrideCrossTieHookLengths { get; set; } = true;
    public double CrossTieStartHookLength_mm { get; set; } = 335.0;
    public double CrossTieEndHookLength_mm { get; set; } = 250.0;

    public TransverseZoneConfig Clone()
    {
        return new TransverseZoneConfig
        {
            Enabled = Enabled,
            Spacing_mm = Spacing_mm,
            HoopEnabled = HoopEnabled,
            HoopBarTypeName = HoopBarTypeName,
            HoopShapeName = HoopShapeName,
            HoopLegOuterLength_mm = HoopLegOuterLength_mm,
            HoopHookTypeName = HoopHookTypeName,
            CrossTieYEnabled = CrossTieYEnabled,
            CrossTieYBarTypeName = CrossTieYBarTypeName,
            CrossTieYShapeName = CrossTieYShapeName,
            CrossTieYCount = CrossTieYCount,
            CrossTieXEnabled = CrossTieXEnabled,
            CrossTieXBarTypeName = CrossTieXBarTypeName,
            CrossTieXShapeName = CrossTieXShapeName,
            CrossTieXCount = CrossTieXCount,
            CrossTieStartHookTypeName = CrossTieStartHookTypeName,
            CrossTieEndHookTypeName = CrossTieEndHookTypeName,
            OverrideCrossTieHookLengths = OverrideCrossTieHookLengths,
            CrossTieStartHookLength_mm = CrossTieStartHookLength_mm,
            CrossTieEndHookLength_mm = CrossTieEndHookLength_mm
        };
    }
}

public sealed class ColumnTransverseConfig
{
    public double BarDiameter_mm { get; set; } = 19.0;
    public double BottomZoneStartZ_mm { get; set; } = -2318.0;
    public double BottomZoneTopZ_mm { get; set; } = 3000.0;
    public double UpperZoneStartZ_mm { get; set; } = 3200.0;
    public double UpperZoneTopZOffsetFromMainTop_mm { get; set; } = 0.0;

    public TransverseZoneConfig BottomZone { get; set; } = new() { Spacing_mm = 100.0 };
    public TransverseZoneConfig UpperZone { get; set; } = new() { Spacing_mm = 200.0 };

    public ColumnTransverseConfig Clone()
    {
        return new ColumnTransverseConfig
        {
            BarDiameter_mm = BarDiameter_mm,
            BottomZoneStartZ_mm = BottomZoneStartZ_mm,
            BottomZoneTopZ_mm = BottomZoneTopZ_mm,
            UpperZoneStartZ_mm = UpperZoneStartZ_mm,
            UpperZoneTopZOffsetFromMainTop_mm = UpperZoneTopZOffsetFromMainTop_mm,
            BottomZone = BottomZone.Clone(),
            UpperZone = UpperZone.Clone()
        };
    }
}

public sealed class ColumnNamingConfig
{
    public string CommentTagPrefix { get; set; } = "ColBuilder:";
    public bool ReplaceExistingBuilderBars { get; set; } = true;
    public string ScheduleMark { get; set; } = "3";
    public bool SetPartitionFromHostName { get; set; } = true;
    public bool SetUnobscuredInActive3D { get; set; } = true;
    public bool Create3DColorFilters { get; set; } = true;

    public ColumnNamingConfig Clone()
    {
        return new ColumnNamingConfig
        {
            CommentTagPrefix = CommentTagPrefix,
            ReplaceExistingBuilderBars = ReplaceExistingBuilderBars,
            ScheduleMark = ScheduleMark,
            SetPartitionFromHostName = SetPartitionFromHostName,
            SetUnobscuredInActive3D = SetUnobscuredInActive3D,
            Create3DColorFilters = Create3DColorFilters
        };
    }
}

/// <summary>
/// Full parametric rebar configuration for a column/pier (Opsi B: uniform bar types in both transverse zones).
/// </summary>
public sealed class ColumnRebarConfig
{
    public string PresetName { get; set; } = "HBR2-Column-P147S";
    public bool UseHostCovers { get; set; } = true;
    public double CoverSide_mm { get; set; } = 50.0;
    public double CoverTop_mm { get; set; } = 50.0;
    public double CoverBot_mm { get; set; } = 50.0;
    public bool AutoTransferMissingStandards { get; set; } = true;
    public string StandardTemplateRvtPath { get; set; } =
        @"D:\HARBOUR ROAD 2\DATA BIM\LOD 350\Tulangan Selatan\Struktur Dimensi P147.S Tulangan TPLT 2.rvt";

    public ColumnLongitudinalConfig Longitudinal { get; set; } = new();
    public ColumnTransverseConfig Transverse { get; set; } = new();
    public ColumnNamingConfig Naming { get; set; } = new();
    public Dictionary<string, RebarMarkConfig> MarkConfigs { get; set; } = CreateDefaultMarkConfigs();

    public static Dictionary<string, RebarMarkConfig> CreateDefaultMarkConfigs()
    {
        return new Dictionary<string, RebarMarkConfig>(StringComparer.OrdinalIgnoreCase)
        {
            ["P1a"]   = new() { Mark = "P1a",   ColorR = 230, ColorG = 57,  ColorB = 70,  Description = "Tulangan utama sisi pendek +Y Tier 1" },
            ["P1a-1"] = new() { Mark = "P1a-1", ColorR = 244, ColorG = 162, ColorB = 97,  Description = "Tulangan utama sisi pendek +Y Tier 2" },
            ["P1a-2"] = new() { Mark = "P1a-2", ColorR = 233, ColorG = 196, ColorB = 106, Description = "Tulangan utama sisi pendek +Y Tier 3" },
            ["P1b"]   = new() { Mark = "P1b",   ColorR = 42,  ColorG = 157, ColorB = 143, Description = "Tulangan utama sisi pendek -Y Tier 1" },
            ["P1b-1"] = new() { Mark = "P1b-1", ColorR = 38,  ColorG = 70,  ColorB = 83,  Description = "Tulangan utama sisi pendek -Y Tier 2" },
            ["P1b-2"] = new() { Mark = "P1b-2", ColorR = 69,  ColorG = 123, ColorB = 157, Description = "Tulangan utama sisi pendek -Y Tier 3" },
            ["P2a"]   = new() { Mark = "P2a",   ColorR = 29,  ColorG = 53,  ColorB = 87,  Description = "Tulangan utama sisi panjang" },
            ["P3"]    = new() { Mark = "P3",    ColorR = 168, ColorG = 218, ColorB = 220, Description = "Sengkang U-hoop" },
            ["P4"]    = new() { Mark = "P4",    ColorR = 109, ColorG = 89,  ColorB = 122, Description = "Cross-tie arah Y" },
            ["P5"]    = new() { Mark = "P5",    ColorR = 82,  ColorG = 183, ColorB = 136, Description = "Cross-tie arah X" },
        };
    }

    /// <summary>
    /// Exact verified configuration matching Pier Single-P147S (Opsi B: 48 sets / 2,628 bars).
    /// </summary>
    public static ColumnRebarConfig CreateHbr2P147SDefault()
    {
        return new ColumnRebarConfig
        {
            PresetName = "HBR2-Column-P147S",
            UseHostCovers = true,
            CoverSide_mm = 50.0,
            CoverTop_mm = 50.0,
            CoverBot_mm = 50.0,
            Longitudinal = new ColumnLongitudinalConfig
            {
                Enabled = true,
                BarDiameter_mm = 32.3,
                StarterShapeName = "M_17A",
                StraightShapeName = "M_00",
                LongFaceBarTypeName = "P2a",
                LongFaceSpacing_mm = 100.0,
                ShortFacePosYBarTypes = new ShortFaceBarTypesConfig
                {
                    Tier1 = "P1a",
                    Tier2 = "P1a-1",
                    Tier3 = "P1a-2"
                },
                ShortFaceNegYBarTypes = new ShortFaceBarTypesConfig
                {
                    Tier1 = "P1b",
                    Tier2 = "P1b-1",
                    Tier3 = "P1b-2"
                },
                ShortFaceSpacing_mm = 105.0,
                BottomEmbedmentLong_mm = 2361.2,
                BottomEmbedmentShort_mm = 2342.5,
                BottomFootOuterLength_mm = 500.0,
                StarterTopZ_mm = 1615.0,
                MidTierLength_mm = 12039.5,
                LapLength_mm = 1615.0,
                TopProtrusionAboveColumn_mm = 2400.0,
                MaxStockLength_mm = 12050.0,
                UseDetectedPilecapForEmbedment = false,
                PilecapBottomClearance_mm = 138.8,
                UseDetectedPierheadForTop = false,
                PierheadTopClearance_mm = 100.0,
                ContactSpliceShift_mm = 32.3
            },
            Transverse = new ColumnTransverseConfig
            {
                BarDiameter_mm = 19.0,
                BottomZoneStartZ_mm = -2318.0,
                BottomZoneTopZ_mm = 3000.0,
                UpperZoneStartZ_mm = 3200.0,
                UpperZoneTopZOffsetFromMainTop_mm = 0.0,
                BottomZone = new TransverseZoneConfig
                {
                    Enabled = true,
                    Spacing_mm = 100.0,
                    HoopEnabled = true,
                    HoopBarTypeName = "P3",
                    HoopShapeName = "Rebar Shape 10",
                    HoopLegOuterLength_mm = 1500.0,
                    HoopHookTypeName = "Stirrup/Tie Seismic - 135 deg.",
                    CrossTieYEnabled = true,
                    CrossTieYBarTypeName = "P4",
                    CrossTieYShapeName = "M_T9",
                    CrossTieYCount = 8,
                    CrossTieXEnabled = true,
                    CrossTieXBarTypeName = "P5",
                    CrossTieXShapeName = "M_T9",
                    CrossTieXCount = 8,
                    CrossTieStartHookTypeName = "Stirrup/Tie Seismic - 135 deg.",
                    CrossTieEndHookTypeName = "Stirrup/Tie - 90 deg.",
                    OverrideCrossTieHookLengths = true,
                    CrossTieStartHookLength_mm = 335.0,
                    CrossTieEndHookLength_mm = 250.0
                },
                UpperZone = new TransverseZoneConfig
                {
                    Enabled = true,
                    Spacing_mm = 200.0,
                    HoopEnabled = true,
                    HoopBarTypeName = "P3",
                    HoopShapeName = "Rebar Shape 10",
                    HoopLegOuterLength_mm = 1500.0,
                    HoopHookTypeName = "Stirrup/Tie Seismic - 135 deg.",
                    CrossTieYEnabled = true,
                    CrossTieYBarTypeName = "P4",
                    CrossTieYShapeName = "M_T9",
                    CrossTieYCount = 8,
                    CrossTieXEnabled = true,
                    CrossTieXBarTypeName = "P5",
                    CrossTieXShapeName = "M_T9",
                    CrossTieXCount = 8,
                    CrossTieStartHookTypeName = "Stirrup/Tie Seismic - 135 deg.",
                    CrossTieEndHookTypeName = "Stirrup/Tie - 90 deg.",
                    OverrideCrossTieHookLengths = true,
                    CrossTieStartHookLength_mm = 335.0,
                    CrossTieEndHookLength_mm = 250.0
                }
            },
            Naming = new ColumnNamingConfig
            {
                CommentTagPrefix = "ColBuilder:",
                ReplaceExistingBuilderBars = true,
                ScheduleMark = "3",
                SetPartitionFromHostName = true,
                SetUnobscuredInActive3D = true
            }
        };
    }

    public ColumnRebarConfig Clone()
    {
        return new ColumnRebarConfig
        {
            PresetName = PresetName,
            UseHostCovers = UseHostCovers,
            CoverSide_mm = CoverSide_mm,
            CoverTop_mm = CoverTop_mm,
            CoverBot_mm = CoverBot_mm,
            Longitudinal = Longitudinal.Clone(),
            Transverse = Transverse.Clone(),
            Naming = Naming.Clone(),
            MarkConfigs = RebarMarkConfig.CloneMap(MarkConfigs)
        };
    }
}
