using Autodesk.Revit.DB;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Geometry;

/// <summary>
/// Projects 3D Revit model coordinates to and from the active 2D view plane
/// (U = RightDirection, V = UpDirection, Depth = ViewDirection).
/// </summary>
public sealed class ViewPlaneProjection
{
    public XYZ Origin { get; }
    public XYZ Right { get; }
    public XYZ Up { get; }
    public XYZ Normal { get; }
    public int Scale { get; }

    public ViewPlaneProjection(View view)
    {
        ArgumentNullException.ThrowIfNull(view);
        Origin = view.Origin;
        Right = view.RightDirection.Normalize();
        Up = view.UpDirection.Normalize();
        Normal = view.ViewDirection.Normalize();
        Scale = Math.Max(1, view.Scale);
    }

    public static bool IsViewSupported(View? view)
    {
        if (view is null || view.IsTemplate) return false;
        return view.ViewType is
            ViewType.FloorPlan or
            ViewType.EngineeringPlan or
            ViewType.CeilingPlan or
            ViewType.Section or
            ViewType.Elevation or
            ViewType.Detail or
            ViewType.AreaPlan;
    }

    public (double U, double V, double Depth) Project(XYZ point)
    {
        XYZ delta = point - Origin;
        return (delta.DotProduct(Right), delta.DotProduct(Up), delta.DotProduct(Normal));
    }

    public (double U, double V, double Depth) ProjectVector(XYZ vector)
    {
        return (vector.DotProduct(Right), vector.DotProduct(Up), vector.DotProduct(Normal));
    }

    public XYZ Unproject(double u, double v, double depth = 0.0)
    {
        return Origin + Right.Multiply(u) + Up.Multiply(v) + Normal.Multiply(depth);
    }

    /// <summary>
    /// Converts a paper-space distance in millimeters to Revit internal model feet
    /// using the active view's scale.
    /// </summary>
    public double MmToModelFeet(double paperMm)
    {
        return (paperMm / 304.8) * Scale;
    }

    /// <summary>
    /// Projects all 8 corners of a BoundingBoxXYZ (accounting for its Transform)
    /// into an axis-aligned 2D rectangle on the view plane.
    /// </summary>
    public Rect2D ProjectBoundingBox(BoundingBoxXYZ? bb)
    {
        if (bb is null) return Rect2D.Empty;

        Transform t = bb.Transform ?? Transform.Identity;
        XYZ min = bb.Min;
        XYZ max = bb.Max;

        double minU = double.PositiveInfinity;
        double minV = double.PositiveInfinity;
        double maxU = double.NegativeInfinity;
        double maxV = double.NegativeInfinity;

        double[] xs = [min.X, max.X];
        double[] ys = [min.Y, max.Y];
        double[] zs = [min.Z, max.Z];

        foreach (double x in xs)
        {
            foreach (double y in ys)
            {
                foreach (double z in zs)
                {
                    XYZ worldPt = t.OfPoint(new XYZ(x, y, z));
                    var (u, v, _) = Project(worldPt);
                    if (u < minU) minU = u;
                    if (u > maxU) maxU = u;
                    if (v < minV) minV = v;
                    if (v > maxV) maxV = v;
                }
            }
        }

        return new Rect2D(minU, minV, maxU, maxV);
    }
}
