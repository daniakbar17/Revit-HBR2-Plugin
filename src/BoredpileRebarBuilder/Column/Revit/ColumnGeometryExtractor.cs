using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using BoredpileRebarBuilder.Column.Models;

namespace BoredpileRebarBuilder.Column.Revit;

/// <summary>
/// Extracts host concrete geometry, local coordinate frame, corner radius, covers,
/// and adjacent pilecap/pierhead context from a Revit column or pier element.
/// </summary>
public static class ColumnGeometryExtractor
{
    private const double FtToMm = 304.8;
    private const double MmToFt = 1.0 / FtToMm;

    public static ColumnGeometryInfo? Extract(Document doc, Element element)
    {
        ArgumentNullException.ThrowIfNull(doc);
        if (element is null)
            return null;

        BuiltInCategory? bic = element.Category?.BuiltInCategory;
        bool isSupportedCategory =
            bic == BuiltInCategory.OST_StructuralColumns ||
            bic == BuiltInCategory.OST_StructuralFoundation;

        if (!isSupportedCategory)
            return null;

        Transform colTr = (element as FamilyInstance)?.GetTransform() ?? Transform.Identity;
        if (!IsValidOrthonormal(colTr))
            colTr = Transform.Identity;

        Transform invTr = colTr.Inverse;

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
        double cornerRadiusMm = 0.0;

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
            else
            {
                cornerRadiusMm = DetectBottomCornerRadiusMm(structSolid, invTr, structMinZ);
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

        XYZ oldBasisX = colTr.BasisX;
        XYZ oldBasisY = colTr.BasisY;
        XYZ oldBasisZ = colTr.BasisZ;
        XYZ worldOrigin = colTr.Origin + oldBasisX * midXFt + oldBasisY * midYFt + oldBasisZ * structMinZ;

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

        var info = new ColumnGeometryInfo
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
            CornerRadius_mm = cornerRadiusMm,
            CoverTop_mm = GetCoverMm(doc, element, BuiltInParameter.CLEAR_COVER_TOP, 50.0),
            CoverBot_mm = GetCoverMm(doc, element, BuiltInParameter.CLEAR_COVER_BOTTOM, 50.0),
            CoverSide_mm = GetCoverMm(doc, element, BuiltInParameter.CLEAR_COVER_OTHER, 50.0)
        };

        DetectPilecapBelow(
            doc,
            element.Id,
            options,
            structMinXWorld,
            structMaxXWorld,
            structMinYWorld,
            structMaxYWorld,
            structBotZWorld,
            info);

        DetectPierheadAbove(
            doc,
            element.Id,
            options,
            structMinXWorld,
            structMaxXWorld,
            structMinYWorld,
            structMaxYWorld,
            structTopZWorld,
            info);

        return info;
    }

    private static double DetectBottomCornerRadiusMm(Solid solid, Transform invTr, double structMinZ)
    {
        double maxRadiusMm = 0.0;
        const double zTolFt = 1e-2;

        foreach (Edge edge in solid.Edges)
        {
            if (edge.AsCurve() is not Arc arc)
                continue;

            XYZ p0 = invTr.OfPoint(arc.GetEndPoint(0));
            XYZ p1 = invTr.OfPoint(arc.GetEndPoint(1));

            if (Math.Abs(p0.Z - structMinZ) < zTolFt && Math.Abs(p1.Z - structMinZ) < zTolFt)
            {
                double rMm = arc.Radius * FtToMm;
                if (rMm > maxRadiusMm)
                    maxRadiusMm = rMm;
            }
        }

        return maxRadiusMm;
    }

    private static void DetectPilecapBelow(
        Document doc,
        ElementId hostId,
        Options options,
        double hostMinXWorld,
        double hostMaxXWorld,
        double hostMinYWorld,
        double hostMaxYWorld,
        double hostBotZWorld,
        ColumnGeometryInfo info)
    {
        var collector = new FilteredElementCollector(doc)
            .OfCategory(BuiltInCategory.OST_StructuralFoundation)
            .WhereElementIsNotElementType();

        double tolZFt = 200.0 * MmToFt;
        double bestVol = 0.0;

        foreach (Element el in collector)
        {
            if (el.Id == hostId)
                continue;

            BoundingBoxXYZ? bbox = el.get_BoundingBox(null);
            if (bbox is null || !OverlapsXY(bbox, hostMinXWorld, hostMaxXWorld, hostMinYWorld, hostMaxYWorld))
                continue;

            var solids = new List<Solid>();
            CollectSolids(el.get_Geometry(options), solids, minVolumeFt3: 1e-6);

            double minZWorld;
            double maxZWorld;
            double vol;

            if (solids.Count > 0)
            {
                Solid largest = solids.OrderByDescending(s => s.Volume).First();
                if (!TryComputeSolidBounds(
                        largest,
                        Transform.Identity,
                        out _, out _, out _, out _, out _, out _,
                        out _, out _, out _, out _,
                        out minZWorld, out maxZWorld))
                {
                    minZWorld = bbox.Min.Z;
                    maxZWorld = bbox.Max.Z;
                }
                vol = largest.Volume;
            }
            else
            {
                minZWorld = bbox.Min.Z;
                maxZWorld = bbox.Max.Z;
                vol = (bbox.Max.X - bbox.Min.X) * (bbox.Max.Y - bbox.Min.Y) * (bbox.Max.Z - bbox.Min.Z);
            }

            if (Math.Abs(maxZWorld - hostBotZWorld) > tolZFt)
                continue;

            double depthMm = (maxZWorld - minZWorld) * FtToMm;
            if (depthMm <= 1e-3)
                continue;

            if (vol > bestVol)
            {
                bestVol = vol;
                info.HasPilecapBelow = true;
                info.DetectedPilecapDepth_mm = depthMm;
                info.DetectedPilecapName = GetElementDisplayName(el);
            }
        }
    }

    private static void DetectPierheadAbove(
        Document doc,
        ElementId hostId,
        Options options,
        double hostMinXWorld,
        double hostMaxXWorld,
        double hostMinYWorld,
        double hostMaxYWorld,
        double hostTopZWorld,
        ColumnGeometryInfo info)
    {
        var categoryFilter = new ElementMulticategoryFilter(new[]
        {
            BuiltInCategory.OST_StructuralFoundation,
            BuiltInCategory.OST_GenericModel,
            BuiltInCategory.OST_StructuralFraming
        });

        var collector = new FilteredElementCollector(doc)
            .WherePasses(categoryFilter)
            .WhereElementIsNotElementType();

        double tolZFt = 200.0 * MmToFt;
        double bestVol = 0.0;

        foreach (Element el in collector)
        {
            if (el.Id == hostId)
                continue;

            BoundingBoxXYZ? bbox = el.get_BoundingBox(null);
            if (bbox is null || !OverlapsXY(bbox, hostMinXWorld, hostMaxXWorld, hostMinYWorld, hostMaxYWorld))
                continue;

            var solids = new List<Solid>();
            CollectSolids(el.get_Geometry(options), solids, minVolumeFt3: 1e-6);

            double minZWorld;
            double maxZWorld;
            double vol;

            if (solids.Count > 0)
            {
                Solid largest = solids.OrderByDescending(s => s.Volume).First();
                if (!TryComputeSolidBounds(
                        largest,
                        Transform.Identity,
                        out _, out _, out _, out _, out _, out _,
                        out _, out _, out _, out _,
                        out minZWorld, out maxZWorld))
                {
                    minZWorld = bbox.Min.Z;
                    maxZWorld = bbox.Max.Z;
                }
                vol = largest.Volume;
            }
            else
            {
                minZWorld = bbox.Min.Z;
                maxZWorld = bbox.Max.Z;
                vol = (bbox.Max.X - bbox.Min.X) * (bbox.Max.Y - bbox.Min.Y) * (bbox.Max.Z - bbox.Min.Z);
            }

            if (Math.Abs(minZWorld - hostTopZWorld) > tolZFt)
                continue;

            double heightMm = (maxZWorld - minZWorld) * FtToMm;
            if (heightMm <= 1e-3)
                continue;

            if (vol > bestVol)
            {
                bestVol = vol;
                info.HasPierheadAbove = true;
                info.DetectedPierheadHeight_mm = heightMm;
                info.DetectedPierheadName = GetElementDisplayName(el);
            }
        }
    }

    private static bool OverlapsXY(
        BoundingBoxXYZ bbox,
        double minX,
        double maxX,
        double minY,
        double maxY)
    {
        return bbox.Max.X >= minX - 1e-3 &&
               bbox.Min.X <= maxX + 1e-3 &&
               bbox.Max.Y >= minY - 1e-3 &&
               bbox.Min.Y <= maxY + 1e-3;
    }

    private static string GetElementDisplayName(Element el)
    {
        string mark = el.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString()?.Trim() ?? string.Empty;
        return !string.IsNullOrWhiteSpace(mark) ? mark : el.Name;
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
