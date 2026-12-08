using Autodesk.Revit.DB;

namespace BoredpileRebarBuilder.BridgeTools.Models;

public sealed class RebarCandidate
{
    public required Element Element { get; init; }
    public required ElementId ElementId { get; init; }
    public ElementId HostId { get; init; } = ElementId.InvalidElementId;

    /// <summary>RebarBarType (Rebar Type) of the bar set; <see cref="ElementId.InvalidElementId"/> when unknown.</summary>
    public ElementId RebarTypeId { get; init; } = ElementId.InvalidElementId;

    public Rect2D HostBox2D { get; set; } = Rect2D.Empty;
    public Rect2D BarBox2D { get; set; } = Rect2D.Empty;

    public double AnchorU { get; set; }
    public double AnchorV { get; set; }
    public double AnchorDepth { get; set; }
    public XYZ AnchorPoint3D { get; set; } = XYZ.Zero;

    public XYZ? DistributionDirection3D { get; set; }
    public double DistributionDirU { get; set; }
    public double DistributionDirV { get; set; }

    public int BarCount { get; set; } = 1;
    public bool IsMultiBar => BarCount > 1;
    public bool IsFreeForm { get; set; }
    public bool CanUseMra { get; set; }

    public RailSide AssignedSide { get; set; } = RailSide.Top;
}
