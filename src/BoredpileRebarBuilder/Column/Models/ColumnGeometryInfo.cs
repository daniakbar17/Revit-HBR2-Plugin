namespace BoredpileRebarBuilder.Column.Models;

/// <summary>
/// 3D point in column local or world coordinates (millimetres).
/// </summary>
public readonly record struct ColumnPoint3D(double X_mm, double Y_mm, double Z_mm);

/// <summary>
/// 3D direction vector in column local or world coordinates.
/// </summary>
public readonly record struct ColumnVector3D(double X, double Y, double Z);

/// <summary>
/// Extracted host geometry and local coordinate frame of a rectangular/rounded-corner column or pier in millimetres.
/// Local X is the short axis [-WidthX/2, +WidthX/2].
/// Local Y is the long axis [-LengthY/2, +LengthY/2].
/// Local Z has column base at 0 and column top at HeightZ_mm.
/// </summary>
public sealed class ColumnGeometryInfo
{
    public long HostId { get; set; }
    public string HostUniqueId { get; set; } = string.Empty;
    public string HostName { get; set; } = string.Empty;
    public string FamilyName { get; set; } = string.Empty;

    // Local-to-world frame (origin at bottom-center of column in mm, unit basis vectors)
    public double OriginX_mm { get; set; }
    public double OriginY_mm { get; set; }
    public double OriginZ_mm { get; set; }

    public double BasisXX { get; set; } = 1.0;
    public double BasisXY { get; set; } = 0.0;
    public double BasisXZ { get; set; } = 0.0;

    public double BasisYX { get; set; } = 0.0;
    public double BasisYY { get; set; } = 1.0;
    public double BasisYZ { get; set; } = 0.0;

    public double BasisZX { get; set; } = 0.0;
    public double BasisZY { get; set; } = 0.0;
    public double BasisZZ { get; set; } = 1.0;

    // Dimensions (mm)
    public double WidthX_mm { get; set; } = 2500.0;
    public double LengthY_mm { get; set; } = 3000.0;
    public double HeightZ_mm { get; set; } = 15600.0;
    public double CornerRadius_mm { get; set; } = 200.0;

    // Host concrete covers (mm)
    public double CoverSide_mm { get; set; } = 50.0;
    public double CoverTop_mm { get; set; } = 50.0;
    public double CoverBot_mm { get; set; } = 50.0;

    // Adjacent detected structural elements
    public bool HasPilecapBelow { get; set; }
    public double DetectedPilecapDepth_mm { get; set; }
    public string DetectedPilecapName { get; set; } = string.Empty;

    public bool HasPierheadAbove { get; set; }
    public double DetectedPierheadHeight_mm { get; set; }
    public string DetectedPierheadName { get; set; } = string.Empty;

    public ColumnPoint3D LocalToWorld(ColumnPoint3D p)
    {
        ColumnVector3D offset = LocalToWorldVector(new ColumnVector3D(p.X_mm, p.Y_mm, p.Z_mm));
        return new ColumnPoint3D(
            OriginX_mm + offset.X,
            OriginY_mm + offset.Y,
            OriginZ_mm + offset.Z);
    }

    public ColumnVector3D LocalToWorldVector(ColumnVector3D v)
    {
        return new ColumnVector3D(
            v.X * BasisXX + v.Y * BasisYX + v.Z * BasisZX,
            v.X * BasisXY + v.Y * BasisYY + v.Z * BasisZY,
            v.X * BasisXZ + v.Y * BasisYZ + v.Z * BasisZZ);
    }

    /// <summary>
    /// Creates the verified HBR2 Pier Single-P147S sample geometry (2500 x 3000 x 15600, R=200).
    /// </summary>
    public static ColumnGeometryInfo CreateHbr2P147SSample()
    {
        return new ColumnGeometryInfo
        {
            HostId = 1590163,
            HostUniqueId = string.Empty,
            HostName = "Pier Single-P147S",
            FamilyName = "Struktur Pier (3000 x 2500)",
            WidthX_mm = 2500.0,
            LengthY_mm = 3000.0,
            HeightZ_mm = 15600.0,
            CornerRadius_mm = 200.0,
            CoverSide_mm = 50.0,
            CoverTop_mm = 50.0,
            CoverBot_mm = 50.0,
            HasPilecapBelow = true,
            DetectedPilecapDepth_mm = 2500.0,
            DetectedPilecapName = "Pilecap-P147S",
            HasPierheadAbove = true,
            DetectedPierheadHeight_mm = 2500.0,
            DetectedPierheadName = "Pierhead Single-147S"
        };
    }
}
