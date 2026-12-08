namespace BoredpileRebarBuilder.Pierhead.Models;

/// <summary>
/// Extracted host geometry and local coordinate frame of a tapered/haunched pierhead in millimetres.
/// Local X is the longitudinal/cantilever axis [-MidWidthX/2, +MidWidthX/2].
/// Local Y is the transverse axis [-TopWidthY/2, +TopWidthY/2].
/// Local Z has pierhead soffit at 0 and pierhead top at TotalHeight_mm.
/// </summary>
public sealed class PierheadGeometryInfo
{
    public long HostElementId { get; set; }
    public string HostName { get; set; } = string.Empty;
    public string FamilyName { get; set; } = string.Empty;
    public string PierTag { get; set; } = string.Empty;

    // Local-to-world frame (origin at bottom-center of pierhead in mm, unit basis vectors)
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

    // Solid dimensions (mm, defaults = HBR2 Simple Span Box 14.3m P147S)
    public double TopWidthX_mm { get; set; } = 6600.0;
    public double MidWidthX_mm { get; set; } = 7000.0;
    public double BottomWidthX_mm { get; set; } = 3000.0;

    public double TopWidthY_mm { get; set; } = 4500.0;
    public double BottomWidthY_mm { get; set; } = 3500.0;

    public double TotalHeight_mm { get; set; } = 2500.0;
    public double UpperBlockHeight_mm { get; set; } = 1000.0;
    public double LowerHaunchHeight_mm { get; set; } = 1500.0;

    public Point3Mm LocalToWorld(Point3Mm p)
    {
        Point3Mm offset = LocalToWorldVector(p);
        return new Point3Mm(
            OriginX_mm + offset.X,
            OriginY_mm + offset.Y,
            OriginZ_mm + offset.Z);
    }

    public Point3Mm LocalToWorldVector(Point3Mm v)
    {
        return new Point3Mm(
            v.X * BasisXX + v.Y * BasisYX + v.Z * BasisZX,
            v.X * BasisXY + v.Y * BasisYY + v.Z * BasisZY,
            v.X * BasisXZ + v.Y * BasisYZ + v.Z * BasisZZ);
    }

    /// <summary>
    /// Half-width in X of the upper tapered block at elevation z (mm).
    /// </summary>
    public double UpperHalfWidthXAtZ(double z)
    {
        double upperH = UpperBlockHeight_mm > 0 ? UpperBlockHeight_mm : 1000.0;
        double t = (z - LowerHaunchHeight_mm) / upperH;
        return MidWidthX_mm * 0.5 - ((MidWidthX_mm - TopWidthX_mm) * 0.5) * t;
    }

    /// <summary>
    /// Half-width in X of the lower haunched block at elevation z (mm).
    /// </summary>
    public double LowerHalfWidthXAtZ(double z)
    {
        double lowerH = LowerHaunchHeight_mm > 0 ? LowerHaunchHeight_mm : 1500.0;
        double t = z / lowerH;
        return BottomWidthX_mm * 0.5 + ((MidWidthX_mm - BottomWidthX_mm) * 0.5) * t;
    }

    /// <summary>
    /// Half-width in Y of the lower haunched block at elevation z (mm).
    /// </summary>
    public double LowerHalfWidthYAtZ(double z)
    {
        double lowerH = LowerHaunchHeight_mm > 0 ? LowerHaunchHeight_mm : 1500.0;
        double t = z / lowerH;
        return BottomWidthY_mm * 0.5 + ((TopWidthY_mm - BottomWidthY_mm) * 0.5) * t;
    }

    /// <summary>
    /// Computes the elevation z on the lower X haunch face corresponding to |x| (mm).
    /// </summary>
    public double LowerHaunchZAtX(double absX)
    {
        double halfBotX = BottomWidthX_mm * 0.5;
        double dx = (MidWidthX_mm - BottomWidthX_mm) * 0.5;
        if (dx <= 1e-9 || absX <= halfBotX)
            return 0.0;
        double lowerH = LowerHaunchHeight_mm > 0 ? LowerHaunchHeight_mm : 1500.0;
        return Math.Min(lowerH, lowerH * (absX - halfBotX) / dx);
    }

    /// <summary>
    /// Computes exact perpendicular clear concrete cover (mm) from a bar centerline point (x, y, z)
    /// to the nearest exterior face of the pierhead solid, minus barRadiusMm.
    /// Positive means inside the solid with that clear cover; negative means outside or breaching.
    /// </summary>
    public double ClearCoverMm(double x, double y, double z, double barRadiusMm)
    {
        double absX = Math.Abs(x);
        double absY = Math.Abs(y);

        double upperH = UpperBlockHeight_mm > 0 ? UpperBlockHeight_mm : 1000.0;
        double lowerH = LowerHaunchHeight_mm > 0 ? LowerHaunchHeight_mm : 1500.0;

        // 1. Upper block sloped X face: |X| <= MidX/2 - ((MidX - TopX)/2) * (z - LowerH) / UpperH
        double sUx = (MidWidthX_mm - TopWidthX_mm) * 0.5 / upperH;
        double xUpper = UpperHalfWidthXAtZ(z);
        double dUpperX = (xUpper - absX) / Math.Sqrt(1.0 + sUx * sUx);

        // 2. Upper block vertical Y face: |Y| <= TopY/2
        double dUpperY = TopWidthY_mm * 0.5 - absY;

        // 3. Lower haunch sloped X face: |X| <= BotX/2 + ((MidX - BotX)/2) * z / LowerH
        double sLx = (MidWidthX_mm - BottomWidthX_mm) * 0.5 / lowerH;
        double xLower = LowerHalfWidthXAtZ(z);
        double dLowerX = (xLower - absX) / Math.Sqrt(1.0 + sLx * sLx);

        // 4. Lower haunch sloped Y face: |Y| <= BotY/2 + ((TopY - BotY)/2) * z / LowerH
        double sLy = (TopWidthY_mm - BottomWidthY_mm) * 0.5 / lowerH;
        double yLower = LowerHalfWidthYAtZ(z);
        double dLowerY = (yLower - absY) / Math.Sqrt(1.0 + sLy * sLy);

        // 5. Top and Bottom Z faces
        double dTop = TotalHeight_mm - z;
        double dBot = z;

        double minCenterDist = Math.Min(
            Math.Min(Math.Min(dUpperX, dUpperY), Math.Min(dLowerX, dLowerY)),
            Math.Min(dTop, dBot));

        return minCenterDist - barRadiusMm;
    }

    public static double ClearCoverMm(PierheadGeometryInfo geom, double x, double y, double z, double barRadiusMm)
    {
        ArgumentNullException.ThrowIfNull(geom);
        return geom.ClearCoverMm(x, y, z, barRadiusMm);
    }

    /// <summary>
    /// Creates the verified HBR2 Simple Span Box 14.3m P147S pierhead sample geometry.
    /// </summary>
    public static PierheadGeometryInfo CreateHbr2P147SSample()
    {
        return new PierheadGeometryInfo
        {
            HostElementId = 0,
            HostName = "Pierhead Single-147S",
            FamilyName = "Struktur Pierhead HBR2 (7000 x 4500 x 2500)",
            PierTag = "P147S",
            TopWidthX_mm = 6600.0,
            MidWidthX_mm = 7000.0,
            BottomWidthX_mm = 3000.0,
            TopWidthY_mm = 4500.0,
            BottomWidthY_mm = 3500.0,
            TotalHeight_mm = 2500.0,
            UpperBlockHeight_mm = 1000.0,
            LowerHaunchHeight_mm = 1500.0
        };
    }
}
