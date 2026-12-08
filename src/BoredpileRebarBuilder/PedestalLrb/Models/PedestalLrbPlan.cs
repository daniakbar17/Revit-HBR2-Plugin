namespace BoredpileRebarBuilder.PedestalLrb.Models;

public readonly record struct PedestalLrbPoint3D(double X_mm, double Y_mm, double Z_mm);

public readonly record struct PedestalLrbVector3D(double X, double Y, double Z);

public readonly record struct PedestalLrbSegment(PedestalLrbPoint3D Start, PedestalLrbPoint3D End)
{
    public double Length_mm
    {
        get
        {
            double dx = End.X_mm - Start.X_mm;
            double dy = End.Y_mm - Start.Y_mm;
            double dz = End.Z_mm - Start.Z_mm;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }
}

public enum PedestalLrbLayoutRule
{
    FixedNumber = 0,
    NumberWithSpacing = 1
}

public sealed class PedestalLrbBarSetPlan
{
    public string Role { get; set; } = string.Empty;
    public string BarTypeName { get; set; } = string.Empty;
    public string ShapeName { get; set; } = string.Empty;
    public double BarDiameter_mm { get; set; }
    public bool IsStirrupTie { get; set; }
    public PedestalLrbLayoutRule LayoutRule { get; set; } = PedestalLrbLayoutRule.FixedNumber;
    public int Quantity { get; set; }
    public double Spacing_mm { get; set; }
    public double ArrayLength_mm { get; set; }
    public PedestalLrbVector3D Normal { get; set; }
    public string? StartHookTypeName { get; set; }
    public string? EndHookTypeName { get; set; }
    public PedestalLrbHookOrientation StartHookOrientation { get; set; } = PedestalLrbHookOrientation.Right;
    public PedestalLrbHookOrientation EndHookOrientation { get; set; } = PedestalLrbHookOrientation.Right;
    public double StartHookRotation_deg { get; set; }
    public double EndHookRotation_deg { get; set; }
    public List<PedestalLrbSegment> Segments { get; set; } = new();

    public double SingleBarLength_mm => Segments.Sum(s => s.Length_mm);
    public double TotalLength_mm => SingleBarLength_mm * Quantity;
    public double EstimatedMass_kg
    {
        get
        {
            double r = BarDiameter_mm * 0.5;
            double areaMm2 = Math.PI * r * r;
            return (TotalLength_mm / 1000.0) * (areaMm2 / 1_000_000.0) * 7850.0;
        }
    }
}

public sealed class PedestalLrbPlan
{
    public PedestalLrbGeometryInfo Geometry { get; set; } = new();
    public List<PedestalLrbBarSetPlan> BarSets { get; set; } = new();
    public List<string> Warnings { get; set; } = new();

    public int TotalSets => BarSets.Count;
    public int TotalBars => BarSets.Sum(s => s.Quantity);
    public double EstimatedTotalMass_kg => BarSets.Sum(s => s.EstimatedMass_kg);

    public Dictionary<string, (int Sets, int Bars, double MassKg)> BreakdownByType()
    {
        var dict = new Dictionary<string, (int Sets, int Bars, double MassKg)>(StringComparer.OrdinalIgnoreCase);
        foreach (PedestalLrbBarSetPlan s in BarSets)
        {
            if (dict.TryGetValue(s.BarTypeName, out var cur))
                dict[s.BarTypeName] = (cur.Sets + 1, cur.Bars + s.Quantity, cur.MassKg + s.EstimatedMass_kg);
            else
                dict[s.BarTypeName] = (1, s.Quantity, s.EstimatedMass_kg);
        }
        return dict;
    }
}
