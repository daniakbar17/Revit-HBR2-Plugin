namespace BoredpileRebarBuilder.PedestalLrb.Models;

/// <summary>
/// Extracted host concrete geometry and local coordinate frame for an LRB Pedestal.
/// </summary>
public sealed class PedestalLrbGeometryInfo
{
    public long HostId { get; set; }
    public string HostName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string TypeName { get; set; } = string.Empty;

    /// <summary>Pedestal dimension along local X (mm).</summary>
    public double LengthX_mm { get; set; } = 900.0;

    /// <summary>Pedestal dimension along local Y (mm).</summary>
    public double WidthY_mm { get; set; } = 1150.0;

    /// <summary>Pedestal height along local Z (mm).</summary>
    public double HeightZ_mm { get; set; } = 238.0;

    public double CoverSide_mm { get; set; } = 50.0;
    public double CoverTop_mm { get; set; } = 50.0;
    public double CoverBot_mm { get; set; } = 50.0;

    /// <summary>World origin (bottom center of pedestal) in feet.</summary>
    public double OriginX_ft { get; set; }
    public double OriginY_ft { get; set; }
    public double OriginZ_ft { get; set; }

    public PedestalLrbVector3D BasisX { get; set; } = new(1, 0, 0);
    public PedestalLrbVector3D BasisY { get; set; } = new(0, 1, 0);
    public PedestalLrbVector3D BasisZ { get; set; } = new(0, 0, 1);

    private const double MmToFt = 1.0 / 304.8;

    public (double X, double Y, double Z) LocalToWorldFeet(PedestalLrbPoint3D localMm)
    {
        double lx = localMm.X_mm * MmToFt;
        double ly = localMm.Y_mm * MmToFt;
        double lz = localMm.Z_mm * MmToFt;

        return (
            OriginX_ft + BasisX.X * lx + BasisY.X * ly + BasisZ.X * lz,
            OriginY_ft + BasisX.Y * lx + BasisY.Y * ly + BasisZ.Y * lz,
            OriginZ_ft + BasisX.Z * lx + BasisY.Z * ly + BasisZ.Z * lz);
    }

    public PedestalLrbVector3D LocalToWorldVector(PedestalLrbVector3D localVec)
    {
        return new PedestalLrbVector3D(
            BasisX.X * localVec.X + BasisY.X * localVec.Y + BasisZ.X * localVec.Z,
            BasisX.Y * localVec.X + BasisY.Y * localVec.Y + BasisZ.Y * localVec.Z,
            BasisX.Z * localVec.X + BasisY.Z * localVec.Y + BasisZ.Z * localVec.Z);
    }
}
