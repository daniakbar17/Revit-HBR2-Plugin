namespace BoredpileRebarBuilder.Column.Models;

public enum ColumnLayoutRule
{
    Single,
    MaximumSpacing,
    FixedNumber
}

public enum ColumnHookOrientation
{
    Left,
    Right
}

public enum ColumnCurveKind
{
    Line,
    Arc
}

/// <summary>
/// Single line or 3-point arc curve segment in column local coordinates (millimetres).
/// </summary>
public sealed class ColumnCurveSegment
{
    public ColumnCurveKind Kind { get; set; } = ColumnCurveKind.Line;
    public ColumnPoint3D Start { get; set; }
    public ColumnPoint3D End { get; set; }
    public ColumnPoint3D? MidPoint { get; set; }
}

/// <summary>
/// Plan for a single Revit Rebar set in column local coordinates (millimetres).
/// </summary>
public sealed class ColumnBarSetPlan
{
    public string Role { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string BarTypeName { get; set; } = string.Empty;
    public string ShapeName { get; set; } = string.Empty;
    public bool UseCreateFromCurvesAsStirrupTie { get; set; }
    public double BarDiameter_mm { get; set; }
    public List<ColumnCurveSegment> Segments { get; set; } = new();
    public ColumnVector3D Normal { get; set; }

    public ColumnLayoutRule LayoutRule { get; set; } = ColumnLayoutRule.MaximumSpacing;
    public double ArrayLength_mm { get; set; }
    public double Spacing_mm { get; set; }
    public int FixedCount { get; set; }
    public bool BarsOnNormalSide { get; set; } = true;
    public bool IncludeFirstBar { get; set; } = true;
    public bool IncludeLastBar { get; set; } = true;

    public string StartHookTypeName { get; set; } = string.Empty;
    public string EndHookTypeName { get; set; } = string.Empty;
    public ColumnHookOrientation StartHookOrientation { get; set; } = ColumnHookOrientation.Right;
    public ColumnHookOrientation EndHookOrientation { get; set; } = ColumnHookOrientation.Right;
    public double StartHookRotation_deg { get; set; }
    public double EndHookRotation_deg { get; set; }
    public bool OverrideHookLengths { get; set; }
    public double StartHookLength_mm { get; set; }
    public double EndHookLength_mm { get; set; }

    public int BarCount { get; set; }
}

/// <summary>
/// Complete computed rebar layout plan for a column/pier.
/// </summary>
public sealed class ColumnPlan
{
    public ColumnGeometryInfo Host { get; set; } = new();
    public double EffectiveCoverSide_mm { get; set; }
    public double EffectiveHoopCornerRadius_mm { get; set; }

    public List<ColumnBarSetPlan> BarSets { get; set; } = new();
    public Dictionary<string, int> BarCountByType { get; set; } = new();
    public Dictionary<string, int> SetCountByType { get; set; } = new();
    public int TotalSets { get; set; }
    public int TotalBars { get; set; }
    public List<string> Warnings { get; set; } = new();
}
