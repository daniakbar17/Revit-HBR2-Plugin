using System.Globalization;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using BoredpileRebarBuilder.Pilecap.Models;

namespace BoredpileRebarBuilder.Pilecap.Revit;

/// <summary>
/// Extracts host concrete geometry, local coordinate frame, covers, and attached piles/pier
/// from a Revit structural foundation pilecap element.
/// </summary>
public static partial class PilecapGeometryExtractor
{
    private const double FtToMm = 304.8;
    private const double MmToFt = 1.0 / FtToMm;

    [GeneratedRegex(@"\bDia\s*[-_:]?\s*(\d+(?:\.\d+)?)", RegexOptions.IgnoreCase)]
    private static partial Regex DiaNameRegex();

    public static PilecapGeometryInfo? Extract(Document doc, Element element)
    {
        ArgumentNullException.ThrowIfNull(doc);
        if (element is null)
            return null;

        bool isFamilyInstance = element is FamilyInstance;
        bool isFoundation = element.Category?.BuiltInCategory == BuiltInCategory.OST_StructuralFoundation;
        if (!isFamilyInstance && !isFoundation)
            return null;

        Transform pcTr = (element as FamilyInstance)?.GetTransform() ?? Transform.Identity;
        if (!IsValidOrthonormal(pcTr))
            pcTr = Transform.Identity;

        Transform invTr = pcTr.Inverse;

        var options = new Options
        {
            ComputeReferences = false,
            DetailLevel = ViewDetailLevel.Fine,
            IncludeNonVisibleObjects = false
        };

        var solids = new List<Solid>();
        CollectSolids(element.get_Geometry(options), solids, minVolumeFt3: 1e-6);

        BoundingBoxXYZ? hostBbox = element.get_BoundingBox(null);

        double structMinX, structMaxX, structMinY, structMaxY, structMinZ, structMaxZ;
        double structMinXWorld, structMaxXWorld, structMinYWorld, structMaxYWorld, structBotZWorld, structTopZWorld;
        double leanThicknessMm = 0.0;

        if (solids.Count > 0)
        {
            Solid structSolid = solids.OrderByDescending(s => s.Volume).First();

            if (!TryComputeSolidBounds(
                    structSolid,
                    invTr,
                    out structMinX, out structMaxX,
                    out structMinY, out structMaxY,
                    out structMinZ, out structMaxZ,
                    out structMinXWorld, out structMaxXWorld,
                    out structMinYWorld, out structMaxYWorld,
                    out structBotZWorld, out structTopZWorld))
            {
                if (hostBbox is null)
                    return null;

                ComputeBboxBounds(
                    hostBbox,
                    invTr,
                    out structMinX, out structMaxX,
                    out structMinY, out structMaxY,
                    out structMinZ, out structMaxZ,
                    out structMinXWorld, out structMaxXWorld,
                    out structMinYWorld, out structMaxYWorld,
                    out structBotZWorld, out structTopZWorld);
            }

            foreach (Solid otherSolid in solids)
            {
                if (ReferenceEquals(otherSolid, structSolid))
                    continue;

                if (TryComputeSolidBounds(
                        otherSolid,
                        invTr,
                        out _, out _, out _, out _,
                        out double smallMinZ, out double smallMaxZ,
                        out _, out _, out _, out _, out _, out _) &&
                    smallMaxZ <= structMinZ + 1e-3)
                {
                    double thicknessMm = (structMinZ - smallMinZ) * FtToMm;
                    if (thicknessMm > leanThicknessMm)
                        leanThicknessMm = thicknessMm;
                }
            }
        }
        else if (hostBbox is not null)
        {
            ComputeBboxBounds(
                hostBbox,
                invTr,
                out structMinX, out structMaxX,
                out structMinY, out structMaxY,
                out structMinZ, out structMaxZ,
                out structMinXWorld, out structMaxXWorld,
                out structMinYWorld, out structMaxYWorld,
                out structBotZWorld, out structTopZWorld);
        }
        else
        {
            return null;
        }

        double spanX = (structMaxX - structMinX) * FtToMm;
        double spanY = (structMaxY - structMinY) * FtToMm;
        double heightZ = (structMaxZ - structMinZ) * FtToMm;

        if (spanX <= 1e-3 || spanY <= 1e-3 || heightZ <= 1e-3)
            return null;

        double midXFt = (structMinX + structMaxX) * 0.5;
        double midYFt = (structMinY + structMaxY) * 0.5;

        XYZ oldBasisX = pcTr.BasisX;
        XYZ oldBasisY = pcTr.BasisY;
        XYZ oldBasisZ = pcTr.BasisZ;
        XYZ worldOrigin = pcTr.Origin + oldBasisX * midXFt + oldBasisY * midYFt + oldBasisZ * structMaxZ;

        XYZ newBasisX;
        XYZ newBasisY;
        XYZ newBasisZ = oldBasisZ;
        double widthX_mm;
        double lengthY_mm;

        if (spanX > spanY + 1e-3)
        {
            newBasisX = oldBasisY;
            newBasisY = -oldBasisX;
            widthX_mm = spanY;
            lengthY_mm = spanX;
        }
        else
        {
            newBasisX = oldBasisX;
            newBasisY = oldBasisY;
            widthX_mm = spanX;
            lengthY_mm = spanY;
        }

        string familyName = (element as FamilyInstance)?.Symbol?.FamilyName ?? element.Name;
        string typeName = element.Name;
        string mark = element.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString()?.Trim() ?? string.Empty;
        string hostName = !string.IsNullOrWhiteSpace(mark) ? mark : typeName;

        var info = new PilecapGeometryInfo
        {
            HostId = element.Id.Value,
            HostUniqueId = element.UniqueId ?? string.Empty,
            HostName = hostName,
            FamilyName = familyName,
            OriginX_mm = worldOrigin.X * FtToMm,
            OriginY_mm = worldOrigin.Y * FtToMm,
            OriginZ_mm = worldOrigin.Z * FtToMm,
            BasisXX = newBasisX.X,
            BasisXY = newBasisX.Y,
            BasisXZ = newBasisX.Z,
            BasisYX = newBasisY.X,
            BasisYY = newBasisY.Y,
            BasisYZ = newBasisY.Z,
            BasisZX = newBasisZ.X,
            BasisZY = newBasisZ.Y,
            BasisZZ = newBasisZ.Z,
            WidthX_mm = widthX_mm,
            LengthY_mm = lengthY_mm,
            HeightZ_mm = heightZ,
            LeanConcreteThickness_mm = leanThicknessMm,
            CoverTop_mm = GetCoverMm(doc, element, BuiltInParameter.CLEAR_COVER_TOP, 75.0),
            CoverBot_mm = GetCoverMm(doc, element, BuiltInParameter.CLEAR_COVER_BOTTOM, 75.0),
            CoverSide_mm = GetCoverMm(doc, element, BuiltInParameter.CLEAR_COVER_OTHER, 75.0)
        };

        info.DetectedPiles = DetectPiles(
            doc,
            element.Id,
            options,
            worldOrigin,
            newBasisX,
            newBasisY,
            widthX_mm,
            lengthY_mm,
            structMinXWorld,
            structMaxXWorld,
            structMinYWorld,
            structMaxYWorld,
            structBotZWorld);

        info.DetectedPier = DetectPier(
            doc,
            element.Id,
            options,
            worldOrigin,
            newBasisX,
            newBasisY,
            widthX_mm,
            lengthY_mm,
            structTopZWorld);

        return info;
    }

    private static List<DetectedPileFootprint> DetectPiles(
        Document doc,
        ElementId hostId,
        Options options,
        XYZ worldOrigin,
        XYZ basisX,
        XYZ basisY,
        double widthX_mm,
        double lengthY_mm,
        double structMinXWorld,
        double structMaxXWorld,
        double structMinYWorld,
        double structMaxYWorld,
        double structBotZWorld)
    {
        var piles = new List<DetectedPileFootprint>();

        var collector = new FilteredElementCollector(doc)
            .OfCategory(BuiltInCategory.OST_StructuralFoundation)
            .WhereElementIsNotElementType();

        foreach (Element el in collector)
        {
            if (el.Id == hostId)
                continue;

            string familyName = (el as FamilyInstance)?.Symbol?.FamilyName ?? el.Name;
            string fullName = $"{familyName} {el.Name}".Trim();

            if (fullName.Contains("Pilecap", StringComparison.OrdinalIgnoreCase) ||
                fullName.Contains("Pier", StringComparison.OrdinalIgnoreCase) ||
                fullName.Contains("Pedestal", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            BoundingBoxXYZ? elBbox = el.get_BoundingBox(null);
            if (elBbox is null)
                continue;

            bool overlapsXY =
                elBbox.Max.X >= structMinXWorld - 1e-3 &&
                elBbox.Min.X <= structMaxXWorld + 1e-3 &&
                elBbox.Max.Y >= structMinYWorld - 1e-3 &&
                elBbox.Min.Y <= structMaxYWorld + 1e-3;
            if (!overlapsXY)
                continue;

            double pileMaxZ = elBbox.Max.Z;
            if (pileMaxZ > structBotZWorld + 1500.0 * MmToFt ||
                pileMaxZ < structBotZWorld - 1000.0 * MmToFt)
            {
                continue;
            }

            double maxRadiusFt = GetMaxCylindricalRadiusFt(el.get_Geometry(options));
            bool hasPileName =
                fullName.Contains("Pile", StringComparison.OrdinalIgnoreCase) ||
                fullName.Contains("BP", StringComparison.OrdinalIgnoreCase) ||
                fullName.Contains("Bored", StringComparison.OrdinalIgnoreCase);

            if (maxRadiusFt <= 1e-6 && !hasPileName)
                continue;

            XYZ centerWorld = el.Location is LocationPoint lp
                ? new XYZ(lp.Point.X, lp.Point.Y, worldOrigin.Z)
                : new XYZ((elBbox.Min.X + elBbox.Max.X) * 0.5, (elBbox.Min.Y + elBbox.Max.Y) * 0.5, worldOrigin.Z);

            XYZ delta = centerWorld - worldOrigin;
            double localX_mm = delta.DotProduct(basisX) * FtToMm;
            double localY_mm = delta.DotProduct(basisY) * FtToMm;

            double radiusMm;
            if (maxRadiusFt > 1e-6)
            {
                radiusMm = maxRadiusFt * FtToMm;
            }
            else if (TryParseDiameterFromName(fullName, out double parsedDiaMm))
            {
                radiusMm = parsedDiaMm * 0.5;
            }
            else
            {
                radiusMm = Math.Max(elBbox.Max.X - elBbox.Min.X, elBbox.Max.Y - elBbox.Min.Y) * 0.5 * FtToMm;
            }

            if (Math.Abs(localX_mm) > widthX_mm * 0.5 + radiusMm ||
                Math.Abs(localY_mm) > lengthY_mm * 0.5 + radiusMm)
            {
                continue;
            }

            string pileMark = el.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString()?.Trim() ?? string.Empty;
            string pileName = !string.IsNullOrWhiteSpace(pileMark) ? pileMark : el.Name;

            piles.Add(new DetectedPileFootprint
            {
                ElementId = el.Id.Value,
                Name = pileName,
                LocalX_mm = localX_mm,
                LocalY_mm = localY_mm,
                Radius_mm = radiusMm
            });
        }

        return piles;
    }

    private static DetectedPierFootprint DetectPier(
        Document doc,
        ElementId hostId,
        Options options,
        XYZ worldOrigin,
        XYZ basisX,
        XYZ basisY,
        double widthX_mm,
        double lengthY_mm,
        double structTopZWorld)
    {
        var categoryFilter = new ElementMulticategoryFilter(new[]
        {
            BuiltInCategory.OST_StructuralColumns,
            BuiltInCategory.OST_StructuralFoundation
        });

        var collector = new FilteredElementCollector(doc)
            .WherePasses(categoryFilter)
            .WhereElementIsNotElementType();

        DetectedPierFootprint best = new();
        bool bestIsColumn = false;
        double bestAreaMm2 = 0.0;

        foreach (Element el in collector)
        {
            if (el.Id == hostId)
                continue;

            BoundingBoxXYZ? elBbox = el.get_BoundingBox(null);
            if (elBbox is null)
                continue;

            if (elBbox.Max.Z <= structTopZWorld + 200.0 * MmToFt ||
                elBbox.Min.Z > structTopZWorld + 200.0 * MmToFt)
            {
                continue;
            }

            XYZ centerWorld = new(
                (elBbox.Min.X + elBbox.Max.X) * 0.5,
                (elBbox.Min.Y + elBbox.Max.Y) * 0.5,
                worldOrigin.Z);

            XYZ centerDelta = centerWorld - worldOrigin;
            double localCx_mm = centerDelta.DotProduct(basisX) * FtToMm;
            double localCy_mm = centerDelta.DotProduct(basisY) * FtToMm;

            if (Math.Abs(localCx_mm) > widthX_mm * 0.5 ||
                Math.Abs(localCy_mm) > lengthY_mm * 0.5)
            {
                continue;
            }

            if (!TryProjectElementXYBounds(
                    el,
                    elBbox,
                    options,
                    worldOrigin,
                    basisX,
                    basisY,
                    out double minX_mm,
                    out double maxX_mm,
                    out double minY_mm,
                    out double maxY_mm))
            {
                continue;
            }

            double areaMm2 = Math.Max(0.0, maxX_mm - minX_mm) * Math.Max(0.0, maxY_mm - minY_mm);
            bool isColumn = el.Category?.BuiltInCategory == BuiltInCategory.OST_StructuralColumns;

            if (!best.HasPier ||
                (isColumn && !bestIsColumn) ||
                (isColumn == bestIsColumn && areaMm2 > bestAreaMm2))
            {
                string mark = el.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString()?.Trim() ?? string.Empty;
                string pierName = !string.IsNullOrWhiteSpace(mark) ? mark : el.Name;

                best = new DetectedPierFootprint
                {
                    HasPier = true,
                    ElementId = el.Id.Value,
                    Name = pierName,
                    MinX_mm = minX_mm,
                    MaxX_mm = maxX_mm,
                    MinY_mm = minY_mm,
                    MaxY_mm = maxY_mm
                };
                bestIsColumn = isColumn;
                bestAreaMm2 = areaMm2;
            }
        }

        return best;
    }

    private static bool TryProjectElementXYBounds(
        Element el,
        BoundingBoxXYZ bbox,
        Options options,
        XYZ worldOrigin,
        XYZ basisX,
        XYZ basisY,
        out double minX_mm,
        out double maxX_mm,
        out double minY_mm,
        out double maxY_mm)
    {
        minX_mm = double.PositiveInfinity;
        maxX_mm = double.NegativeInfinity;
        minY_mm = double.PositiveInfinity;
        maxY_mm = double.NegativeInfinity;

        var solids = new List<Solid>();
        CollectSolids(el.get_Geometry(options), solids, minVolumeFt3: 1e-6);

        bool hasPoint = false;
        if (solids.Count > 0)
        {
            Solid largest = solids.OrderByDescending(s => s.Volume).First();
            foreach (Face face in largest.Faces)
            {
                Mesh? mesh = face.Triangulate();
                if (mesh is null)
                    continue;

                for (int i = 0; i < mesh.Vertices.Count; i++)
                {
                    XYZ delta = mesh.Vertices[i] - worldOrigin;
                    double lx = delta.DotProduct(basisX) * FtToMm;
                    double ly = delta.DotProduct(basisY) * FtToMm;
                    if (lx < minX_mm) minX_mm = lx;
                    if (lx > maxX_mm) maxX_mm = lx;
                    if (ly < minY_mm) minY_mm = ly;
                    if (ly > maxY_mm) maxY_mm = ly;
                    hasPoint = true;
                }
            }
        }

        if (!hasPoint)
        {
            foreach (XYZ corner in GetBboxCorners(bbox))
            {
                XYZ delta = corner - worldOrigin;
                double lx = delta.DotProduct(basisX) * FtToMm;
                double ly = delta.DotProduct(basisY) * FtToMm;
                if (lx < minX_mm) minX_mm = lx;
                if (lx > maxX_mm) maxX_mm = lx;
                if (ly < minY_mm) minY_mm = ly;
                if (ly > maxY_mm) maxY_mm = ly;
                hasPoint = true;
            }
        }

        return hasPoint;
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

    private static double GetMaxCylindricalRadiusFt(GeometryElement? geomElem)
    {
        if (geomElem is null)
            return 0.0;

        double maxRadiusFt = 0.0;
        var solids = new List<Solid>();
        CollectSolids(geomElem, solids, minVolumeFt3: 1e-9);

        foreach (Solid solid in solids)
        {
            foreach (Face face in solid.Faces)
            {
                if (face is CylindricalFace cyl)
                {
                    double r = cyl.get_Radius(0).GetLength();
                    if (r > maxRadiusFt)
                        maxRadiusFt = r;
                }
            }

            foreach (Edge edge in solid.Edges)
            {
                if (edge.AsCurve() is Arc arc && arc.Radius > maxRadiusFt)
                    maxRadiusFt = arc.Radius;
            }
        }

        return maxRadiusFt;
    }

    private static bool TryComputeSolidBounds(
        Solid solid,
        Transform invTr,
        out double minX, out double maxX,
        out double minY, out double maxY,
        out double minZ, out double maxZ,
        out double minXWorld, out double maxXWorld,
        out double minYWorld, out double maxYWorld,
        out double minZWorld, out double maxZWorld)
    {
        minX = double.PositiveInfinity;
        maxX = double.NegativeInfinity;
        minY = double.PositiveInfinity;
        maxY = double.NegativeInfinity;
        minZ = double.PositiveInfinity;
        maxZ = double.NegativeInfinity;

        minXWorld = double.PositiveInfinity;
        maxXWorld = double.NegativeInfinity;
        minYWorld = double.PositiveInfinity;
        maxYWorld = double.NegativeInfinity;
        minZWorld = double.PositiveInfinity;
        maxZWorld = double.NegativeInfinity;

        bool anyVertex = false;

        foreach (Face face in solid.Faces)
        {
            Mesh? mesh = face.Triangulate();
            if (mesh is null)
                continue;

            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                XYZ w = mesh.Vertices[i];
                XYZ p = invTr.OfPoint(w);

                if (p.X < minX) minX = p.X;
                if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Y > maxY) maxY = p.Y;
                if (p.Z < minZ) minZ = p.Z;
                if (p.Z > maxZ) maxZ = p.Z;

                if (w.X < minXWorld) minXWorld = w.X;
                if (w.X > maxXWorld) maxXWorld = w.X;
                if (w.Y < minYWorld) minYWorld = w.Y;
                if (w.Y > maxYWorld) maxYWorld = w.Y;
                if (w.Z < minZWorld) minZWorld = w.Z;
                if (w.Z > maxZWorld) maxZWorld = w.Z;

                anyVertex = true;
            }
        }

        return anyVertex;
    }

    private static void ComputeBboxBounds(
        BoundingBoxXYZ bbox,
        Transform invTr,
        out double minX, out double maxX,
        out double minY, out double maxY,
        out double minZ, out double maxZ,
        out double minXWorld, out double maxXWorld,
        out double minYWorld, out double maxYWorld,
        out double minZWorld, out double maxZWorld)
    {
        minX = double.PositiveInfinity;
        maxX = double.NegativeInfinity;
        minY = double.PositiveInfinity;
        maxY = double.NegativeInfinity;
        minZ = double.PositiveInfinity;
        maxZ = double.NegativeInfinity;

        foreach (XYZ w in GetBboxCorners(bbox))
        {
            XYZ p = invTr.OfPoint(w);
            if (p.X < minX) minX = p.X;
            if (p.X > maxX) maxX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.Y > maxY) maxY = p.Y;
            if (p.Z < minZ) minZ = p.Z;
            if (p.Z > maxZ) maxZ = p.Z;
        }

        minXWorld = bbox.Min.X;
        maxXWorld = bbox.Max.X;
        minYWorld = bbox.Min.Y;
        maxYWorld = bbox.Max.Y;
        minZWorld = bbox.Min.Z;
        maxZWorld = bbox.Max.Z;
    }

    private static XYZ[] GetBboxCorners(BoundingBoxXYZ bbox)
    {
        XYZ min = bbox.Min;
        XYZ max = bbox.Max;
        return new[]
        {
            new XYZ(min.X, min.Y, min.Z),
            new XYZ(max.X, min.Y, min.Z),
            new XYZ(min.X, max.Y, min.Z),
            new XYZ(max.X, max.Y, min.Z),
            new XYZ(min.X, min.Y, max.Z),
            new XYZ(max.X, min.Y, max.Z),
            new XYZ(min.X, max.Y, max.Z),
            new XYZ(max.X, max.Y, max.Z)
        };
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

    private static bool TryParseDiameterFromName(string text, out double diameterMm)
    {
        Match match = DiaNameRegex().Match(text);
        if (match.Success &&
            double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double val) &&
            val > 0)
        {
            diameterMm = val;
            return true;
        }

        diameterMm = 0.0;
        return false;
    }

    private static double GetCoverMm(Document doc, Element element, BuiltInParameter bip, double fallbackMm)
    {
        Parameter? param = element.get_Parameter(bip);
        if (param is null || param.StorageType != StorageType.ElementId)
            return fallbackMm;

        ElementId coverId = param.AsElementId();
        if (coverId == ElementId.InvalidElementId)
            return fallbackMm;

        return doc.GetElement(coverId) is RebarCoverType coverType
            ? coverType.CoverDistance * FtToMm
            : fallbackMm;
    }
}
