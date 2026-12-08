using System.Globalization;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.Revit;

/// <summary>
/// Extracts cylindrical host geometry and cover parameters from a Revit bored pile element.
/// </summary>
public static partial class PileGeometryExtractor
{
    private const double FtToMm = 304.8;

    [GeneratedRegex(@"\bDia\s*[-_:]?\s*(\d+(?:\.\d+)?)", RegexOptions.IgnoreCase)]
    private static partial Regex DiaNameRegex();

    public static PileGeometryInfo? Extract(Document doc, Element element)
    {
        ArgumentNullException.ThrowIfNull(doc);
        if (element is null)
            return null;

        bool isFamilyInstance = element is FamilyInstance;
        bool isFoundation = element.Category?.BuiltInCategory == BuiltInCategory.OST_StructuralFoundation;
        if (!isFamilyInstance && !isFoundation)
            return null;

        BoundingBoxXYZ? bbox = element.get_BoundingBox(null);

        // 1. Center XY: prefer LocationPoint, fallback to bounding box center.
        double centerXFt;
        double centerYFt;
        if (element.Location is LocationPoint lp)
        {
            centerXFt = lp.Point.X;
            centerYFt = lp.Point.Y;
        }
        else if (bbox is not null)
        {
            centerXFt = (bbox.Min.X + bbox.Max.X) * 0.5;
            centerYFt = (bbox.Min.Y + bbox.Max.Y) * 0.5;
        }
        else
        {
            return null;
        }

        // 2. Traverse solid geometry for accurate ZBot/ZTop and cylindrical radius.
        double zMinFt = double.PositiveInfinity;
        double zMaxFt = double.NegativeInfinity;
        bool foundSolidZ = false;
        double maxRadiusFt = 0.0;

        var options = new Options
        {
            ComputeReferences = false,
            DetailLevel = ViewDetailLevel.Fine,
            IncludeNonVisibleObjects = false
        };

        GeometryElement? geomElem = element.get_Geometry(options);
        TraverseGeometry(geomElem, ref zMinFt, ref zMaxFt, ref foundSolidZ, ref maxRadiusFt);

        if (!foundSolidZ)
        {
            if (bbox is null)
                return null;
            zMinFt = bbox.Min.Z;
            zMaxFt = bbox.Max.Z;
        }

        string familyName = (element as FamilyInstance)?.Symbol?.FamilyName ?? element.Name;
        string typeName = element.Name;

        // 3. Diameter (mm): cylindrical face/arc radius * 2 -> "Dia <num>" in name -> bbox width.
        double diameterMm;
        if (maxRadiusFt > 1e-6)
        {
            diameterMm = maxRadiusFt * 2.0 * FtToMm;
        }
        else if (TryParseDiameterFromName($"{familyName} {typeName}", out double parsedDiaMm))
        {
            diameterMm = parsedDiaMm;
        }
        else if (bbox is not null)
        {
            double dx = bbox.Max.X - bbox.Min.X;
            double dy = bbox.Max.Y - bbox.Min.Y;
            diameterMm = Math.Max(dx, dy) * FtToMm;
        }
        else
        {
            return null;
        }

        string mark = element.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString()?.Trim() ?? string.Empty;
        string hostName = !string.IsNullOrWhiteSpace(mark) ? mark : typeName;

        return new PileGeometryInfo
        {
            HostId = element.Id.Value,
            HostUniqueId = element.UniqueId ?? string.Empty,
            HostName = hostName,
            FamilyName = familyName,
            CenterX_mm = centerXFt * FtToMm,
            CenterY_mm = centerYFt * FtToMm,
            Diameter_mm = diameterMm,
            ZBot_mm = zMinFt * FtToMm,
            ZTop_mm = zMaxFt * FtToMm,
            CoverSide_mm = GetCoverMm(doc, element, BuiltInParameter.CLEAR_COVER_OTHER, 75.0),
            CoverBot_mm = GetCoverMm(doc, element, BuiltInParameter.CLEAR_COVER_BOTTOM, 75.0),
            CoverTop_mm = GetCoverMm(doc, element, BuiltInParameter.CLEAR_COVER_TOP, 40.0)
        };
    }

    private static void TraverseGeometry(
        GeometryElement? geomElem,
        ref double zMinFt,
        ref double zMaxFt,
        ref bool foundSolidZ,
        ref double maxRadiusFt)
    {
        if (geomElem is null)
            return;

        foreach (GeometryObject obj in geomElem)
        {
            if (obj is GeometryInstance gi)
            {
                TraverseGeometry(gi.GetInstanceGeometry(), ref zMinFt, ref zMaxFt, ref foundSolidZ, ref maxRadiusFt);
                continue;
            }

            if (obj is not Solid solid || solid.Volume <= 1e-9)
                continue;

            foreach (Face face in solid.Faces)
            {
                if (face is CylindricalFace cyl)
                {
                    double r = cyl.get_Radius(0).GetLength();
                    if (r > maxRadiusFt)
                        maxRadiusFt = r;
                }

                Mesh? mesh = face.Triangulate();
                if (mesh is null)
                    continue;

                for (int i = 0; i < mesh.Vertices.Count; i++)
                {
                    double z = mesh.Vertices[i].Z;
                    if (z < zMinFt) zMinFt = z;
                    if (z > zMaxFt) zMaxFt = z;
                    foundSolidZ = true;
                }
            }

            foreach (Edge edge in solid.Edges)
            {
                if (edge.AsCurve() is Arc arc && arc.Radius > maxRadiusFt)
                    maxRadiusFt = arc.Radius;
            }
        }
    }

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
