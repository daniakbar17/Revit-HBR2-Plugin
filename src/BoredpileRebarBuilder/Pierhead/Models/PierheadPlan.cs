namespace BoredpileRebarBuilder.Pierhead.Models;

/// <summary>
/// 3D point or direction vector in pierhead local or world coordinates (millimetres).
/// </summary>
public readonly record struct Point3Mm(double X, double Y, double Z)
{
    public static Point3Mm operator +(Point3Mm a, Point3Mm b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Point3Mm operator -(Point3Mm a, Point3Mm b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Point3Mm operator *(Point3Mm a, double s) => new(a.X * s, a.Y * s, a.Z * s);

    public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

    public double DistanceTo(Point3Mm other) => (this - other).Length;
}

public enum PierheadSetKind
{
    Uniform,
    Varying,
    Single
}

public enum PierheadBarStyle
{
    Standard,
    StirrupTie
}

public enum PierheadHookKind
{
    None,
    Stirrup135,
    Standard135
}

/// <summary>
/// Open polyline of a single rebar instance in pierhead local coordinates (millimetres).
/// </summary>
public sealed class PierheadBarCurve
{
    public List<Point3Mm> Points { get; set; } = new();

    public double TotalLengthMm()
    {
        if (Points.Count < 2)
            return 0.0;

        double total = 0.0;
        for (int i = 1; i < Points.Count; i++)
        {
            total += Points[i - 1].DistanceTo(Points[i]);
        }
        return total;
    }
}

/// <summary>
/// Specification for a single Revit Rebar set (Uniform, Varying, or Single) in pierhead local coordinates (mm).
/// </summary>
public sealed class PierheadRebarSetSpec
{
    public string Mark { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public double Diameter_mm { get; set; }
    public double UnitMassKgPerM { get; set; }
    public PierheadSetKind Kind { get; set; }
    public PierheadBarStyle Style { get; set; }
    public PierheadHookKind HookKind { get; set; }
    public int ArrayCount { get; set; }
    public double ArrayLength_mm { get; set; }
    public Point3Mm NormalDir { get; set; }
    public List<PierheadBarCurve> Curves { get; set; } = new();
    public Point3Mm InwardTarget0 { get; set; }
    public Point3Mm InwardTarget1 { get; set; }

    /// <summary>
    /// Preferred hook Y direction for web stirrups (-1, 0, +1) so y &lt; 0 hooks point +Y and y &gt; 0 hooks point -Y.
    /// </summary>
    public int PreferredHookYSign { get; set; }
}

/// <summary>
/// Per-mark summary statistics in a computed PierheadPlan.
/// </summary>
public sealed class PierheadMarkSummary
{
    public string Mark { get; set; } = string.Empty;
    public double Diameter_mm { get; set; }
    public int Sets { get; set; }
    public int Bars { get; set; }
    public double MinLengthMm { get; set; }
    public double MaxLengthMm { get; set; }
    public double TotalKg { get; set; }
}

/// <summary>
/// Complete deterministic rebar layout plan for a pierhead host.
/// </summary>
public sealed class PierheadPlan
{
    public PierheadGeometryInfo Host { get; set; } = new();
    public List<PierheadRebarSetSpec> Sets { get; set; } = new();
    public int TotalSets { get; set; }
    public int VaryingSets { get; set; }
    public int UniformSets { get; set; }
    public int SingleSets { get; set; }
    public int TotalBars { get; set; }
    public double EstimatedD19Kg { get; set; }
    public double EstimatedD32Kg { get; set; }
    public double EstimatedTotalKg { get; set; }
    public double MinClearCoverMm { get; set; }
    public int CoverViolationCount { get; set; }
    public List<string> Warnings { get; set; } = new();
    public List<PierheadMarkSummary> MarkSummaries { get; set; } = new();
}
