using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using BoredpileRebarBuilder.PedestalLrb.Models;

namespace BoredpileRebarBuilder.PedestalLrb.Revit;

/// <summary>
/// Extracts host concrete geometry, local coordinate frame, and cover settings from Pedestal LRB elements.
/// </summary>
public static class PedestalLrbGeometryExtractor
{
    private const double FtToMm = 304.8;
    private const double MmToFt = 1.0 / FtToMm;

    public static bool IsSupportedHost(Element? element)
    {
        BuiltInCategory? bic = element?.Category?.BuiltInCategory;
        return bic == BuiltInCategory.OST_StructuralFoundation ||
               bic == BuiltInCategory.OST_GenericModel ||
               bic == BuiltInCategory.OST_StructuralColumns ||
               bic == BuiltInCategory.OST_StructuralFraming;
    }

    public static PedestalLrbGeometryInfo? Extract(Document doc, Element element)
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

        Transform tr = ResolveLocalTransform(element);
        Transform invTr = tr.Inverse;

        double minX = double.PositiveInfinity, maxX = double.NegativeInfinity;
        double minY = double.PositiveInfinity, maxY = double.NegativeInfinity;
        double minZ = double.PositiveInfinity, maxZ = double.NegativeInfinity;

        foreach (XYZ w in worldVerts)
        {
            XYZ p = invTr.OfPoint(w);
            if (p.X < minX) minX = p.X;
            if (p.X > maxX) maxX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.Y > maxY) maxY = p.Y;
            if (p.Z < minZ) minZ = p.Z;
            if (p.Z > maxZ) maxZ = p.Z;
        }

        double spanXFt = maxX - minX;
        double spanYFt = maxY - minY;
        double spanZFt = maxZ - minZ;

        if (spanXFt <= 1e-3 || spanYFt <= 1e-3 || spanZFt <= 1e-3)
            return null;

        double midXFt = 0.5 * (minX + maxX);
        double midYFt = 0.5 * (minY + maxY);
        XYZ worldOrigin = tr.Origin + tr.BasisX * midXFt + tr.BasisY * midYFt + tr.BasisZ * minZ;

        double coverSide = ReadCoverMm(doc, element, BuiltInParameter.CLEAR_COVER_OTHER, 50.0);
        double coverTop = ReadCoverMm(doc, element, BuiltInParameter.CLEAR_COVER_TOP, coverSide);
        double coverBot = ReadCoverMm(doc, element, BuiltInParameter.CLEAR_COVER_BOTTOM, coverSide);

        string typeName = string.Empty;
        ElementId typeId = element.GetTypeId();
        if (typeId != ElementId.InvalidElementId)
            typeName = doc.GetElement(typeId)?.Name ?? string.Empty;

        return new PedestalLrbGeometryInfo
        {
            HostId = element.Id.Value,
            HostName = element.Name ?? $"Pedestal-{element.Id.Value}",
            CategoryName = element.Category?.Name ?? string.Empty,
            TypeName = typeName,
            LengthX_mm = Math.Round(spanXFt * FtToMm, 2),
            WidthY_mm = Math.Round(spanYFt * FtToMm, 2),
            HeightZ_mm = Math.Round(spanZFt * FtToMm, 2),
            CoverSide_mm = coverSide,
            CoverTop_mm = coverTop,
            CoverBot_mm = coverBot,
            OriginX_ft = worldOrigin.X,
            OriginY_ft = worldOrigin.Y,
            OriginZ_ft = worldOrigin.Z,
            BasisX = new PedestalLrbVector3D(tr.BasisX.X, tr.BasisX.Y, tr.BasisX.Z),
            BasisY = new PedestalLrbVector3D(tr.BasisY.X, tr.BasisY.Y, tr.BasisY.Z),
            BasisZ = new PedestalLrbVector3D(tr.BasisZ.X, tr.BasisZ.Y, tr.BasisZ.Z)
        };
    }

    private static Transform ResolveLocalTransform(Element element)
    {
        if (element is FamilyInstance fi)
        {
            Transform ft = fi.GetTransform();
            XYZ bx = new XYZ(ft.BasisX.X, ft.BasisX.Y, 0.0);
            if (bx.GetLength() > 1e-6)
            {
                bx = bx.Normalize();
                XYZ bz = XYZ.BasisZ;
                XYZ by = bz.CrossProduct(bx).Normalize();
                Transform t = Transform.Identity;
                t.Origin = ft.Origin;
                t.BasisX = bx;
                t.BasisY = by;
                t.BasisZ = bz;
                return t;
            }
        }

        return Transform.Identity;
    }

    private static double ReadCoverMm(Document doc, Element element, BuiltInParameter bip, double fallbackMm)
    {
        Parameter? p = element.get_Parameter(bip);
        if (p is null || p.StorageType != StorageType.ElementId)
            return fallbackMm;

        ElementId coverId = p.AsElementId();
        if (coverId == ElementId.InvalidElementId)
            return fallbackMm;

        if (doc.GetElement(coverId) is RebarCoverType coverType)
            return Math.Round(coverType.CoverDistance * FtToMm, 2);

        return fallbackMm;
    }

    private static void CollectSolids(GeometryElement? geoElem, List<Solid> solids, double minVolumeFt3)
    {
        if (geoElem is null)
            return;

        foreach (GeometryObject obj in geoElem)
        {
            if (obj is Solid s && s.Volume > minVolumeFt3 && s.Faces.Size > 0)
            {
                solids.Add(s);
            }
            else if (obj is GeometryInstance gi)
            {
                CollectSolids(gi.GetInstanceGeometry(), solids, minVolumeFt3);
            }
        }
    }

    private static List<XYZ> CollectVertices(Solid solid)
    {
        var pts = new List<XYZ>();
        foreach (Edge edge in solid.Edges)
        {
            IList<XYZ> tess = edge.Tessellate();
            for (int i = 0; i < tess.Count; i++)
                pts.Add(tess[i]);
        }
        return pts;
    }
}
