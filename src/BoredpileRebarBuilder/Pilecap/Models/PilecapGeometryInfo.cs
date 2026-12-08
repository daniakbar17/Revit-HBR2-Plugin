namespace BoredpileRebarBuilder.Pilecap.Models;

/// <summary>
/// 3D point in pilecap local or world coordinates (millimetres).
/// </summary>
public readonly record struct LocalPoint3D(double X_mm, double Y_mm, double Z_mm);

/// <summary>
/// 3D direction vector in pilecap local or world coordinates.
/// </summary>
public readonly record struct LocalVector3D(double X, double Y, double Z);

/// <summary>
/// Footing-attached bored pile footprint projected into pilecap local XY coordinates (millimetres).
/// </summary>
public sealed class DetectedPileFootprint
{
    public long ElementId { get; set; }
    public string Name { get; set; } = string.Empty;
    public double LocalX_mm { get; set; }
    public double LocalY_mm { get; set; }
    public double Radius_mm { get; set; }
}

/// <summary>
/// Column/pier footprint bounding box projected into pilecap local XY coordinates (millimetres).
/// </summary>
public sealed class DetectedPierFootprint
{
    public bool HasPier { get; set; }
    public long ElementId { get; set; }
    public string Name { get; set; } = string.Empty;
    public double MinX_mm { get; set; }
    public double MaxX_mm { get; set; }
    public double MinY_mm { get; set; }
    public double MaxY_mm { get; set; }
}

/// <summary>
/// Extracted host geometry and local coordinate frame of a rectangular pilecap in millimetres.
/// Local X is the short transversal axis [-WidthX/2, +WidthX/2].
/// Local Y is the long longitudinal axis [-LengthY/2, +LengthY/2].
/// Local Z has top of pilecap at 0 and bottom of pilecap at -HeightZ_mm.
/// </summary>
public sealed class PilecapGeometryInfo
{
    public long HostId { get; set; }
    public string HostUniqueId { get; set; } = string.Empty;
    public string HostName { get; set; } = string.Empty;
    public string FamilyName { get; set; } = string.Empty;

    // Local-to-world frame (origin in mm, unit basis vectors)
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
    public double WidthX_mm { get; set; } = 6900.0;
    public double LengthY_mm { get; set; } = 11400.0;
    public double HeightZ_mm { get; set; } = 2500.0;
    public double LeanConcreteThickness_mm { get; set; } = 100.0;

    // Host concrete covers (mm)
    public double CoverTop_mm { get; set; } = 75.0;
    public double CoverBot_mm { get; set; } = 75.0;
    public double CoverSide_mm { get; set; } = 75.0;

    public List<DetectedPileFootprint> DetectedPiles { get; set; } = new();
    public DetectedPierFootprint DetectedPier { get; set; } = new();

    public LocalPoint3D LocalToWorld(LocalPoint3D p)
    {
        LocalVector3D offset = LocalToWorldVector(new LocalVector3D(p.X_mm, p.Y_mm, p.Z_mm));
        return new LocalPoint3D(
            OriginX_mm + offset.X,
            OriginY_mm + offset.Y,
            OriginZ_mm + offset.Z);
    }

    public LocalVector3D LocalToWorldVector(LocalVector3D v)
    {
        return new LocalVector3D(
            v.X * BasisXX + v.Y * BasisYX + v.Z * BasisZX,
            v.X * BasisXY + v.Y * BasisYY + v.Z * BasisZY,
            v.X * BasisXZ + v.Y * BasisYZ + v.Z * BasisZZ);
    }

    /// <summary>
    /// Creates the verified HBR2 Pilecap-P147S sample geometry (11400 x 6900 x 2500, 6 piles, 1 pier).
    /// </summary>
    public static PilecapGeometryInfo CreateHbr2P147SSample()
    {
        return new PilecapGeometryInfo
        {
            HostId = 1590162,
            HostUniqueId = string.Empty,
            HostName = "Pilecap-P147S",
            FamilyName = "Pilecap (11400 x 6900 x 2500)",
            WidthX_mm = 6900.0,
            LengthY_mm = 11400.0,
            HeightZ_mm = 2500.0,
            LeanConcreteThickness_mm = 100.0,
            CoverTop_mm = 75.0,
            CoverBot_mm = 75.0,
            CoverSide_mm = 75.0,
            DetectedPiles = new List<DetectedPileFootprint>
            {
                new() { ElementId = 1, Name = "BP-NW", LocalX_mm = -2250.0, LocalY_mm =  4500.0, Radius_mm = 900.0 },
                new() { ElementId = 2, Name = "BP-NE", LocalX_mm =  2250.0, LocalY_mm =  4500.0, Radius_mm = 900.0 },
                new() { ElementId = 3, Name = "BP-MW", LocalX_mm = -2250.0, LocalY_mm =     0.0, Radius_mm = 900.0 },
                new() { ElementId = 4, Name = "BP-ME", LocalX_mm =  2250.0, LocalY_mm =     0.0, Radius_mm = 900.0 },
                new() { ElementId = 5, Name = "BP-SW", LocalX_mm = -2250.0, LocalY_mm = -4500.0, Radius_mm = 900.0 },
                new() { ElementId = 6, Name = "BP-SE", LocalX_mm =  2250.0, LocalY_mm = -4500.0, Radius_mm = 900.0 }
            },
            DetectedPier = new DetectedPierFootprint
            {
                HasPier = true,
                ElementId = 100,
                Name = "Pier-P147S",
                MinX_mm = -1250.0,
                MaxX_mm = 1250.0,
                MinY_mm = -1500.0,
                MaxY_mm = 1500.0
            }
        };
    }
}
