namespace BoredpileRebarBuilder.Models;

public sealed class MainBarPlan
{
    public int RingIndex { get; set; }
    public int SegmentIndex { get; set; }
    public string BarTypeName { get; set; } = string.Empty;
    public string ShapeName { get; set; } = "M_00";
    public double Angle_deg { get; set; }
    public double Radius_mm { get; set; }
    public double X_mm { get; set; }
    public double Y_mm { get; set; }
    public double ZStart_mm { get; set; }
    public double ZEnd_mm { get; set; }
    public double Length_mm => ZEnd_mm - ZStart_mm;
}

public sealed class SpiralPlan
{
    public string Role { get; set; } = "MainSpiral"; // "MainSpiral" or "SpliceSpiral"
    public string BarTypeName { get; set; } = string.Empty;
    public string ShapeName { get; set; } = "M_SP";
    public double OuterRadius_mm { get; set; }
    public double ZStart_mm { get; set; }
    public double Height_mm { get; set; }
    public double Pitch_mm { get; set; }
    public int BaseFinishingTurns { get; set; }
    public int TopFinishingTurns { get; set; }
    public double ZEnd_mm => ZStart_mm + Height_mm;
}

public sealed class StiffenerRingPlan
{
    public string Role { get; set; } = "MainStiffener"; // "MainStiffener" or "PdaHeadStiffener"
    public string BarTypeName { get; set; } = "B3";
    public string ShapeName { get; set; } = "M_T3";
    public double OuterRadius_mm { get; set; }
    public double OverlapArcLengthA_mm { get; set; }
    public double ZStart_mm { get; set; }
    public double DistributionLength_mm { get; set; }
    public double Spacing_mm { get; set; }
    public int EstimatedQuantity { get; set; }
    public bool UseNumberWithSpacing { get; set; } = false;
    public double ZEnd_mm => ZStart_mm + DistributionLength_mm;
}

public sealed class HeadMeshBarPlan
{
    public int LayerIndex { get; set; } // 0 = X-direction (top), 1 = Y-direction (below)
    public int BarIndex { get; set; }
    public string BarTypeName { get; set; } = "B6";
    public string ShapeName { get; set; } = "M_02";
    public string HookTypeName { get; set; } = "Standard - 90 deg.";
    public double StartX_mm { get; set; }
    public double StartY_mm { get; set; }
    public double EndX_mm { get; set; }
    public double EndY_mm { get; set; }
    public double Z_mm { get; set; }
    public double NormalX { get; set; }
    public double NormalY { get; set; }
    public double ChordLength_mm => Math.Sqrt(
        (EndX_mm - StartX_mm) * (EndX_mm - StartX_mm) +
        (EndY_mm - StartY_mm) * (EndY_mm - StartY_mm));
}

public sealed class TopDowelPlan
{
    public int RingIndex { get; set; }
    public string BarTypeName { get; set; } = "B5";
    public string ShapeName { get; set; } = "M_T10";
    public string EndHookTypeName { get; set; } = "Standard - 180 deg.";
    public bool HookPointsInward { get; set; } = true;
    public double Angle_deg { get; set; }
    public double Radius_mm { get; set; }
    public double X_mm { get; set; }
    public double Y_mm { get; set; }
    public double ZStart_mm { get; set; }
    public double ZEnd_mm { get; set; }
    public double DistanceToNearestMainBar_mm { get; set; }
}

public sealed class CageSummary
{
    public int TotalRebarSets { get; set; }
    public int TotalBarCount { get; set; }
    public double MainBarRadius_mm { get; set; }
    public double SpiralOuterRadius_mm { get; set; }
    public double EstimatedTotalSteelMass_kg { get; set; }
    public Dictionary<string, int> SetCountsByType { get; set; } = new();
}

public sealed class CagePlan
{
    public PileGeometryInfo Pile { get; set; } = new();
    public double EffectiveCoverSide_mm { get; set; }
    public double EffectiveCoverBot_mm { get; set; }
    public List<MainBarPlan> MainBars { get; set; } = new();
    public List<SpiralPlan> Spirals { get; set; } = new();
    public StiffenerRingPlan? StiffenerRing { get; set; }
    public StiffenerRingPlan? PdaHeadStiffenerRing { get; set; }
    public List<TopDowelPlan> TopDowels { get; set; } = new();
    public List<HeadMeshBarPlan> HeadMeshBars { get; set; } = new();
    public CageSummary Summary { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}
