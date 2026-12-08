namespace BoredpileRebarBuilder.Pilecap.Models;

public enum PilecapLayoutRule
{
    Single,
    MaximumSpacing,
    FixedNumber
}

public enum PilecapHookOrientation
{
    Left,
    Right
}

/// <summary>
/// Plan for a single Revit Rebar set in pilecap local coordinates (millimetres).
/// </summary>
public sealed class PilecapBarSetPlan
{
    public string Role { get; set; } = string.Empty;
    public string BarTypeName { get; set; } = string.Empty;
    public string ShapeName { get; set; } = string.Empty;
    public double BarDiameter_mm { get; set; }
    public List<LocalPoint3D> PolylinePoints { get; set; } = new();
    public LocalVector3D Normal { get; set; }

    public PilecapLayoutRule LayoutRule { get; set; } = PilecapLayoutRule.MaximumSpacing;
    public double ArrayLength_mm { get; set; }
    public double Spacing_mm { get; set; }
    public int FixedCount { get; set; }
    public bool BarsOnNormalSide { get; set; } = true;
    public bool IncludeFirstBar { get; set; } = true;
    public bool IncludeLastBar { get; set; } = true;

    public string StartHookTypeName { get; set; } = string.Empty;
    public string EndHookTypeName { get; set; } = string.Empty;
    public PilecapHookOrientation StartHookOrientation { get; set; } = PilecapHookOrientation.Right;
    public PilecapHookOrientation EndHookOrientation { get; set; } = PilecapHookOrientation.Right;
    public double StartHookRotation_deg { get; set; }
    public double EndHookRotation_deg { get; set; }

    public List<int> ExcludedBarIndices { get; set; } = new();
    public int TotalSlotCount { get; set; }
    public int ActiveBarCount => Math.Max(0, TotalSlotCount - ExcludedBarIndices.Count);
}

/// <summary>
/// Complete computed rebar layout plan for a rectangular pilecap.
/// </summary>
public sealed class PilecapPlan
{
    public PilecapGeometryInfo Host { get; set; } = new();
    public double EffectiveCoverTop_mm { get; set; }
    public double EffectiveCoverBot_mm { get; set; }
    public double EffectiveCoverSide_mm { get; set; }

    public List<PilecapBarSetPlan> BarSets { get; set; } = new();
    public Dictionary<string, int> BarCountByType { get; set; } = new();
    public Dictionary<string, int> SetCountByType { get; set; } = new();
    public int TotalSets { get; set; }
    public int TotalBars { get; set; }
    public List<string> Warnings { get; set; } = new();
}
