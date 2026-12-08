namespace BoredpileRebarBuilder.BridgeTools.Models;

/// <summary>
/// Axis-aligned rectangle in 2D view-plane coordinates (U = View.RightDirection, V = View.UpDirection),
/// measured in Revit internal units (model feet).
/// </summary>
public readonly record struct Rect2D(double MinU, double MinV, double MaxU, double MaxV)
{
    public static Rect2D Empty => new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);

    public bool IsValid =>
        !double.IsNaN(MinU) && !double.IsNaN(MinV) && !double.IsNaN(MaxU) && !double.IsNaN(MaxV) &&
        !double.IsInfinity(MinU) && !double.IsInfinity(MinV) && !double.IsInfinity(MaxU) && !double.IsInfinity(MaxV) &&
        MaxU >= MinU && MaxV >= MinV;

    public double Width => IsValid ? MaxU - MinU : 0.0;
    public double Height => IsValid ? MaxV - MinV : 0.0;
    public double CenterU => IsValid ? (MinU + MaxU) * 0.5 : 0.0;
    public double CenterV => IsValid ? (MinV + MaxV) * 0.5 : 0.0;

    public Rect2D Expand(double margin)
    {
        if (!IsValid) return this;
        return new Rect2D(MinU - margin, MinV - margin, MaxU + margin, MaxV + margin);
    }

    public Rect2D Translate(double du, double dv)
    {
        if (!IsValid) return this;
        return new Rect2D(MinU + du, MinV + dv, MaxU + du, MaxV + dv);
    }

    public bool Intersects(Rect2D other, double gap = 0.0)
    {
        if (!IsValid || !other.IsValid) return false;
        return MinU < other.MaxU + gap &&
               MaxU + gap > other.MinU &&
               MinV < other.MaxV + gap &&
               MaxV + gap > other.MinV;
    }

    public bool Contains(double u, double v)
    {
        if (!IsValid) return false;
        return u >= MinU && u <= MaxU && v >= MinV && v <= MaxV;
    }

    public Rect2D Union(Rect2D other)
    {
        if (!IsValid) return other;
        if (!other.IsValid) return this;
        return new Rect2D(
            Math.Min(MinU, other.MinU),
            Math.Min(MinV, other.MinV),
            Math.Max(MaxU, other.MaxU),
            Math.Max(MaxV, other.MaxV));
    }

    public static Rect2D FromCenter(double centerU, double centerV, double width, double height)
    {
        double hw = Math.Abs(width) * 0.5;
        double hh = Math.Abs(height) * 0.5;
        return new Rect2D(centerU - hw, centerV - hh, centerU + hw, centerV + hh);
    }
}
