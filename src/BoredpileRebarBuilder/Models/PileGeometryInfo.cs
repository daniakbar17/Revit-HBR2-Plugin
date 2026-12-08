namespace BoredpileRebarBuilder.Models;

/// <summary>
/// Extracted host geometry of a single cylindrical bored pile in millimetres.
/// </summary>
public sealed class PileGeometryInfo
{
    public long HostId { get; set; }
    public string HostUniqueId { get; set; } = string.Empty;
    public string HostName { get; set; } = string.Empty;
    public string FamilyName { get; set; } = string.Empty;
    public double CenterX_mm { get; set; }
    public double CenterY_mm { get; set; }
    public double Diameter_mm { get; set; } = 1800.0;
    public double ZBot_mm { get; set; } = -55802.0;
    public double ZTop_mm { get; set; } = -2802.0;
    public double CoverSide_mm { get; set; } = 75.0;
    public double CoverBot_mm { get; set; } = 75.0;
    public double CoverTop_mm { get; set; } = 40.0;

    public double Radius_mm => Diameter_mm * 0.5;
    public double Length_mm => ZTop_mm - ZBot_mm;
}
