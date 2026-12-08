using Autodesk.Revit.DB;
using BoredpileRebarBuilder.Pierhead.Models;

namespace BoredpileRebarBuilder.Pierhead.Revit;

/// <summary>
/// Extracts host concrete geometry, local coordinate frame, and tapered/haunched dimensions
/// from Revit pierhead elements (GenericModel, StructuralFraming, StructuralFoundation, StructuralColumns).
/// </summary>
public static class PierheadGeometryExtractor
{
    private const double FtToMm = 304.8;
    private const double MmToFt = 1.0 / FtToMm;

    public static bool IsSupportedHost(Element? element)
    {
        BuiltInCategory? bic = element?.Category?.BuiltInCategory;
        return bic == BuiltInCategory.OST_GenericModel ||
               bic == BuiltInCategory.OST_StructuralFraming ||
               bic == BuiltInCategory.OST_StructuralFoundation ||
               bic == BuiltInCategory.OST_StructuralColumns;
    }

    public static List<PierheadGeometryInfo> ExtractMany(Document doc, IEnumerable<Element> elements)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(elements);

        var result = new List<PierheadGeometryInfo>();
        foreach (Element el in elements)
        {
            PierheadGeometryInfo? info = Extract(doc, el);
            if (info is not null)
                result.Add(info);
        }
        return result;
    }

    public static PierheadGeometryInfo? Extract(Document doc, Element element)
    {
        ArgumentNullException.ThrowIfNull(doc);
        if (element is null || !IsSupportedHost(element))
            return null;

        var options = new Options
        {
            ComputeReferences = false,
            DetailLevel = ViewDetailLevel.Fine,
            IncludeNonVisibleObjects = false
        };

        var solids = new List<Solid>();
        CollectSolids(element.get_Geometry(options), solids, minVolumeFt3: 1e-6);
        if (solids.Count == 0)
            return null;

        double maxSolidVol = solids.Max(s => s.Volume);
        double minStructuralVol = maxSolidVol * 0.01;
        var worldVerts = new List<XYZ>();
        foreach (Solid s in solids)
        {
            if (s.Volume >= minStructuralVol)
                worldVerts.AddRange(CollectVertices(s));
        }
        if (worldVerts.Count < 4)
            return null;

        Transform tr = ResolveLocalTransform(element, worldVerts);
        Transform invTr = tr.Inverse;

        var localVerts = new List<XYZ>(worldVerts.Count);
        double minX = double.PositiveInfinity, maxX = double.NegativeInfinity;
        double minY = double.PositiveInfinity, maxY = double.NegativeInfinity;
        double minZ = double.PositiveInfinity, maxZ = double.NegativeInfinity;

        foreach (XYZ w in worldVerts)
        {
            XYZ p = invTr.OfPoint(w);
            localVerts.Add(p);
            if (p.X < minX) minX = p.X;
            if (p.X > maxX) maxX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.Y > maxY) maxY = p.Y;
            if (p.Z < minZ) minZ = p.Z;
            if (p.Z > maxZ) maxZ = p.Z;
        }

        double spanXFt = maxX - minX;
        double spanYFt = maxY - minY;
        double totalHFt = maxZ - minZ;

        if (spanXFt <= 1e-3 || spanYFt <= 1e-3 || totalHFt <= 1e-3)
            return null;

        double midXFt = 0.5 * (minX + maxX);
        double midYFt = 0.5 * (minY + maxY);
        XYZ worldOrigin = tr.Origin + tr.BasisX * midXFt + tr.BasisY * midYFt + tr.BasisZ * minZ;

        double halfMaxXFt = 0.5 * spanXFt;
        double zTolFt = Math.Min(15.0 * MmToFt, totalHFt * 0.05);
        double xTolFt = Math.Min(15.0 * MmToFt, halfMaxXFt * 0.05);

        double botMinX = double.PositiveInfinity, botMaxX = double.NegativeInfinity;
        double botMinY = double.PositiveInfinity, botMaxY = double.NegativeInfinity;
        double topMinX = double.PositiveInfinity, topMaxX = double.NegativeInfinity;
        double topMinY = double.PositiveInfinity, topMaxY = double.NegativeInfinity;
        double haunchMinZ = double.PositiveInfinity, haunchMaxZ = double.NegativeInfinity;
        bool hasBot = false, hasTop = false, hasHaunch = false;

        foreach (XYZ raw in localVerts)
        {
            double x = raw.X - midXFt;
            double y = raw.Y - midYFt;
            double z = raw.Z - minZ;

            if (z <= zTolFt)
            {
                if (x < botMinX) botMinX = x;
                if (x > botMaxX) botMaxX = x;
                if (y < botMinY) botMinY = y;
                if (y > botMaxY) botMaxY = y;
                hasBot = true;
            }

            if (z >= totalHFt - zTolFt)
            {
                if (x < topMinX) topMinX = x;
                if (x > topMaxX) topMaxX = x;
                if (y < topMinY) topMinY = y;
                if (y > topMaxY) topMaxY = y;
                hasTop = true;
            }

            if (Math.Abs(x) >= halfMaxXFt - xTolFt)
            {
                if (z < haunchMinZ) haunchMinZ = z;
                if (z > haunchMaxZ) haunchMaxZ = z;
                hasHaunch = true;
            }
        }

        double totalH_mm = totalHFt * FtToMm;
        double midWidthX_mm = spanXFt * FtToMm;
        double topWidthY_mm = hasTop ? (topMaxY - topMinY) * FtToMm : spanYFt * FtToMm;
        double botWidthY_mm = hasBot ? (botMaxY - botMinY) * FtToMm : topWidthY_mm;
        double topWidthX_mm = hasTop ? (topMaxX - topMinX) * FtToMm : midWidthX_mm;
        double botWidthX_mm = hasBot ? (botMaxX - botMinX) * FtToMm : midWidthX_mm;

        double lowerHaunchH_mm;
        if (hasHaunch)
        {
            double zHaunchBreakMm = haunchMinZ * FtToMm;
            if (zHaunchBreakMm > 50.0 && zHaunchBreakMm < totalH_mm - 50.0)
                lowerHaunchH_mm = zHaunchBreakMm;
            else
                lowerHaunchH_mm = totalH_mm * 0.6;
        }
        else
        {
            lowerHaunchH_mm = totalH_mm * 0.6;
        }

        double upperBlockH_mm = Math.Max(1.0, totalH_mm - lowerHaunchH_mm);

        string familyName = (element as FamilyInstance)?.Symbol?.FamilyName ?? element.Name;
        string mark = element.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString()?.Trim() ?? string.Empty;
        string hostName = !string.IsNullOrWhiteSpace(mark) ? mark : element.Name;
        string pierTag = !string.IsNullOrWhiteSpace(mark)
            ? mark
            : (!string.IsNullOrWhiteSpace(element.Name) ? element.Name : $"PH-{element.Id.Value}");

        return new PierheadGeometryInfo
        {
            HostElementId = element.Id.Value,
            HostName = hostName,
            FamilyName = familyName,
            PierTag = pierTag,
            OriginX_mm = worldOrigin.X * FtToMm,
            OriginY_mm = worldOrigin.Y * FtToMm,
            OriginZ_mm = worldOrigin.Z * FtToMm,
            BasisXX = tr.BasisX.X,
            BasisXY = tr.BasisX.Y,
            BasisXZ = tr.BasisX.Z,
            BasisYX = tr.BasisY.X,
            BasisYY = tr.BasisY.Y,
            BasisYZ = tr.BasisY.Z,
            BasisZX = tr.BasisZ.X,
            BasisZY = tr.BasisZ.Y,
            BasisZZ = tr.BasisZ.Z,
            TopWidthX_mm = topWidthX_mm,
            MidWidthX_mm = midWidthX_mm,
            BottomWidthX_mm = botWidthX_mm,
            TopWidthY_mm = topWidthY_mm,
            BottomWidthY_mm = botWidthY_mm,
            TotalHeight_mm = totalH_mm,
            UpperBlockHeight_mm = upperBlockH_mm,
            LowerHaunchHeight_mm = lowerHaunchH_mm
        };
    }

    private static Transform ResolveLocalTransform(Element element, List<XYZ> worldVerts)
    {
        if (element is FamilyInstance fi)
        {
            Transform tr = fi.GetTransform();
            if (IsValidOrthonormal(tr))
                return tr;
        }

        // Fallback to 2D principal axes in XY plane with vertical Z
        double meanX = 0.0, meanY = 0.0;
        foreach (XYZ v in worldVerts)
        {
            meanX += v.X;
            meanY += v.Y;
        }
        meanX /= worldVerts.Count;
        meanY /= worldVerts.Count;

        double cxx = 0.0, cxy = 0.0, cyy = 0.0;
        foreach (XYZ v in worldVerts)
        {
            double dx = v.X - meanX;
            double dy = v.Y - meanY;
            cxx += dx * dx;
            cxy += dx * dy;
            cyy += dy * dy;
        }

        double angle = 0.5 * Math.Atan2(2.0 * cxy, cxx - cyy);
        var bx = new XYZ(Math.Cos(angle), Math.Sin(angle), 0.0);
        var by = new XYZ(-Math.Sin(angle), Math.Cos(angle), 0.0);

        Transform pca = Transform.Identity;
        pca.BasisX = bx;
        pca.BasisY = by;
        pca.BasisZ = XYZ.BasisZ;
        pca.Origin = XYZ.Zero;
        return pca;
    }

    private static void CollectSolids(GeometryElement? geomElem, List<Solid> solids, double minVolumeFt3)
    {
        if (geomElem is null)
            return;

        foreach (GeometryObject obj in geomElem)
        {
            if (obj is GeometryInstance gi)
            {
                CollectSolids(gi.GetInstanceGeometry(), solids, minVolumeFt3);
                continue;
            }

            if (obj is Solid solid && solid.Volume > minVolumeFt3)
            {
                solids.Add(solid);
            }
        }
    }

    private static List<XYZ> CollectVertices(Solid solid)
    {
        var verts = new List<XYZ>();
        foreach (Face face in solid.Faces)
        {
            Mesh? mesh = face.Triangulate();
            if (mesh is null)
                continue;

            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                verts.Add(mesh.Vertices[i]);
            }
        }
        return verts;
    }

    private static bool IsValidOrthonormal(Transform? tr)
    {
        if (tr is null)
            return false;

        if (!IsFinite(tr.Origin) || !IsFinite(tr.BasisX) || !IsFinite(tr.BasisY) || !IsFinite(tr.BasisZ))
            return false;

        const double tol = 1e-4;
        if (Math.Abs(tr.BasisX.GetLength() - 1.0) > tol ||
            Math.Abs(tr.BasisY.GetLength() - 1.0) > tol ||
            Math.Abs(tr.BasisZ.GetLength() - 1.0) > tol)
        {
            return false;
        }

        if (Math.Abs(tr.BasisX.DotProduct(tr.BasisY)) > tol ||
            Math.Abs(tr.BasisY.DotProduct(tr.BasisZ)) > tol ||
            Math.Abs(tr.BasisZ.DotProduct(tr.BasisX)) > tol)
        {
            return false;
        }

        return tr.BasisX.CrossProduct(tr.BasisY).DotProduct(tr.BasisZ) > 0.99;
    }

    private static bool IsFinite(XYZ v) =>
        double.IsFinite(v.X) && double.IsFinite(v.Y) && double.IsFinite(v.Z);
}
