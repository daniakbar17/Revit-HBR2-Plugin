using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Reads the raw values a rebar schedule needs (host mark, bar number, diameter,
/// shape code, lengths, shape dimensions and a normalized 2D outline) directly from
/// Revit <see cref="Rebar"/> elements. All Revit units are converted to millimetres
/// or metres so the model rows stay unit-agnostic.
/// </summary>
public static class RebarScheduleExtractorService
{
    private const double MmPerFoot = 304.8;
    private const double MeterPerFoot = 0.3048;
    private const double GeometryEpsilon = 1e-6;
    private const double MaxPolylineStepEpsilon = 1e-6;

    /// <summary>
    /// Collects every rebar in scope and converts it into a raw
    /// <see cref="RebarScheduleRow"/>. A single unreadable bar is skipped instead of
    /// aborting the whole extraction.
    /// </summary>
    public static List<RebarScheduleRow> ExtractRawRows(
        Document doc,
        UIDocument uiDoc,
        RebarScheduleOptions options)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(options);

        List<Rebar> rebars = CollectRebars(doc, uiDoc, options.Scope);
        var rows = new List<RebarScheduleRow>(rebars.Count);

        foreach (Rebar rebar in rebars)
        {
            try
            {
                rows.Add(BuildRow(doc, rebar));
            }
            catch
            {
                // A bar whose host was deleted or whose shape cannot be evaluated must
                // not stop the remaining bars from being scheduled.
            }
        }

        return rows;
    }

    private static RebarScheduleRow BuildRow(Document doc, Rebar rebar)
    {
        int quantity = TryGetQuantity(rebar);
        double barLengthMm = ReadBarLengthMm(rebar);
        double totalLengthM = ReadTotalLengthM(rebar, barLengthMm, quantity);

        return new RebarScheduleRow
        {
            HostMark = ReadHostMark(doc, rebar),
            Partition = ReadStringParameter(rebar, BuiltInParameter.NUMBER_PARTITION_PARAM),
            RebarNumber = ReadRebarNumber(rebar),
            BarType = ReadBarTypeName(doc, rebar),
            BarDiameterMm = ReadBarDiameterMm(doc, rebar),
            ShapeCode = ReadShapeCode(doc, rebar),
            Quantity = quantity,
            SpacingMm = ReadSpacingMm(rebar),
            BarLengthMm = barLengthMm,
            TotalLengthM = totalLengthM,
            DimAMm = TryReadLengthMm(rebar, "A"),
            DimBMm = TryReadLengthMm(rebar, "B"),
            DimCMm = TryReadLengthMm(rebar, "C"),
            DimDMm = TryReadLengthMm(rebar, "D"),
            DimEMm = TryReadLengthMm(rebar, "E"),
            DimFMm = TryReadLengthMm(rebar, "F"),
            Comments = ReadStringParameter(rebar, BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS),
            ShapePoints2D = ReadShapePoints2D(rebar)
        };
    }

    private static List<Rebar> CollectRebars(Document doc, UIDocument uiDoc, ScheduleScope scope)
    {
        switch (scope)
        {
            case ScheduleScope.ActiveView:
                ArgumentNullException.ThrowIfNull(uiDoc);
                if (uiDoc.ActiveView is null)
                {
                    return [];
                }

                return new FilteredElementCollector(doc, uiDoc.ActiveView.Id)
                    .OfClass(typeof(Rebar))
                    .WhereElementIsNotElementType()
                    .Cast<Rebar>()
                    .ToList();

            case ScheduleScope.SelectedElements:
                ArgumentNullException.ThrowIfNull(uiDoc);
                return CollectSelectedRebars(doc, uiDoc);

            default:
                return new FilteredElementCollector(doc)
                    .OfClass(typeof(Rebar))
                    .WhereElementIsNotElementType()
                    .Cast<Rebar>()
                    .ToList();
        }
    }

    private static List<Rebar> CollectSelectedRebars(Document doc, UIDocument uiDoc)
    {
        var rebars = new List<Rebar>();
        var seen = new HashSet<long>();

        foreach (ElementId id in uiDoc.Selection.GetElementIds())
        {
            if (id is null || id == ElementId.InvalidElementId)
            {
                continue;
            }

            Element? element = doc.GetElement(id);
            if (element is null)
            {
                continue;
            }

            if (element is Rebar rebar)
            {
                if (seen.Add(rebar.Id.Value))
                {
                    rebars.Add(rebar);
                }

                continue;
            }

            // A selected concrete host contributes all rebars it hosts.
            try
            {
                RebarHostData? hostData = RebarHostData.GetRebarHostData(element);
                if (hostData is null)
                {
                    continue;
                }

                foreach (Rebar hosted in hostData.GetRebarsInHost())
                {
                    if (hosted is not null && seen.Add(hosted.Id.Value))
                    {
                        rebars.Add(hosted);
                    }
                }
            }
            catch
            {
                // Elements that are not rebar hosts are simply ignored.
            }
        }

        return rebars;
    }

    private static string ReadHostMark(Document doc, Rebar rebar)
    {
        Element? host = null;

        try
        {
            ElementId hostId = rebar.GetHostId();
            if (hostId is not null && hostId != ElementId.InvalidElementId)
            {
                host = doc.GetElement(hostId);
            }
        }
        catch
        {
            // Unhosted or malformed bars fall back to "-" below.
        }

        string mark = ReadStringParameter(host, BuiltInParameter.ALL_MODEL_MARK);
        if (string.IsNullOrWhiteSpace(mark) && host is not null)
        {
            mark = host.Name;
        }

        mark = mark.Trim();
        return mark.Length > 0 ? mark : "-";
    }

    private static string ReadRebarNumber(Rebar rebar)
    {
        string number = ReadStringParameter(rebar, BuiltInParameter.REBAR_NUMBER);
        if (string.IsNullOrWhiteSpace(number))
        {
            number = ReadStringParameter(rebar, BuiltInParameter.REBAR_ELEM_SCHEDULE_MARK);
        }

        return number.Trim();
    }

    /// <summary>
    /// Reads the name of the instance's bar type element (for example "D16"). The type
    /// carries diameter, unit mass and shape metadata, and is what Revit shows in a
    /// "Type" schedule column.
    /// </summary>
    private static string ReadBarTypeName(Document doc, Rebar rebar)
    {
        try
        {
            ElementId typeId = rebar.GetTypeId();
            if (typeId is null || typeId == ElementId.InvalidElementId)
            {
                return string.Empty;
            }

            return (doc.GetElement(typeId)?.Name ?? string.Empty).Trim();
        }
        catch
        {
            return string.Empty;
        }
    }

    private static double ReadBarDiameterMm(Document doc, Rebar rebar)
    {
        try
        {
            if (doc.GetElement(rebar.GetTypeId()) is RebarBarType barType)
            {
                double modelDiameter = barType.BarModelDiameter;
                if (modelDiameter > GeometryEpsilon)
                {
                    return modelDiameter * MmPerFoot;
                }
            }
        }
        catch
        {
            // Fall back to the instance diameter parameter below.
        }

        double diameter = ReadDoubleParameter(rebar, BuiltInParameter.REBAR_BAR_DIAMETER);
        return diameter > GeometryEpsilon ? diameter * MmPerFoot : 0.0;
    }

    private static string ReadShapeCode(Document doc, Rebar rebar)
    {
        try
        {
            ElementId shapeId = rebar.GetShapeId();
            if (shapeId is not null && shapeId != ElementId.InvalidElementId)
            {
                string name = doc.GetElement(shapeId)?.Name ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(name))
                {
                    return name.Trim();
                }
            }
        }
        catch
        {
            // Free-form bars have no shape definition.
        }

        return "-";
    }

    private static int TryGetQuantity(Rebar rebar)
    {
        try
        {
            return Math.Max(0, rebar.Quantity);
        }
        catch
        {
            return 0;
        }
    }

    private static double ReadBarLengthMm(Rebar rebar)
    {
        double barLengthFeet = ReadDoubleParameter(rebar, BuiltInParameter.REBAR_ELEM_LENGTH);
        if (barLengthFeet > GeometryEpsilon)
        {
            return barLengthFeet * MmPerFoot;
        }

        return SumCenterlineLengthFeet(rebar) * MmPerFoot;
    }

    private static double ReadTotalLengthM(Rebar rebar, double barLengthMm, int quantity)
    {
        double totalLengthFeet = ReadDoubleParameter(rebar, BuiltInParameter.REBAR_ELEM_TOTAL_LENGTH);
        if (totalLengthFeet > GeometryEpsilon)
        {
            return totalLengthFeet * MeterPerFoot;
        }

        return (barLengthMm / 1000.0) * quantity;
    }

    /// <summary>
    /// Reads rebar shape parameter A..F as millimetres. Non-length or empty
    /// parameters return <c>null</c> so the schedule can leave the cell blank.
    /// </summary>
    private static double? TryReadLengthMm(Rebar rebar, string parameterName)
    {
        try
        {
            return TryParameterAsMm(rebar.LookupParameter(parameterName));
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Reads the bar spacing (mm) from the native spacing parameter. Free-form or singly
    /// placed bars have no spacing, so <c>null</c> is returned and the cell stays blank.
    /// </summary>
    private static double? ReadSpacingMm(Rebar rebar)
    {
        try
        {
            double? spacing = TryParameterAsMm(
                rebar.get_Parameter(BuiltInParameter.REBAR_ELEM_BAR_SPACING));

            return spacing ?? TryParameterAsMm(rebar.LookupParameter("Spacing"));
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Converts a double parameter from Revit internal units (feet) to millimetres.
    /// </summary>
    private static double? TryParameterAsMm(Parameter? parameter)
    {
        if (parameter is null ||
            !parameter.HasValue ||
            parameter.StorageType != StorageType.Double)
        {
            return null;
        }

        double value = parameter.AsDouble();
        return double.IsNaN(value) || double.IsInfinity(value) ? null : value * MmPerFoot;
    }

    private static double SumCenterlineLengthFeet(Rebar rebar)
    {
        try
        {
            IList<Curve> curves = rebar.GetCenterlineCurves(
                false,
                false,
                false,
                MultiplanarOption.IncludeOnlyPlanarCurves,
                0);

            double total = 0.0;

            foreach (Curve curve in curves)
            {
                if (curve is null)
                {
                    continue;
                }

                try
                {
                    double length = curve.Length;
                    if (!double.IsNaN(length) && !double.IsInfinity(length))
                    {
                        total += Math.Abs(length);
                        continue;
                    }
                }
                catch
                {
                    // Curves without an analytic length are measured by tessellation.
                }

                total += TessellatedLength(curve);
            }

            return total;
        }
        catch
        {
            return 0.0;
        }
    }

    private static double TessellatedLength(Curve curve)
    {
        try
        {
            IList<XYZ> points = curve.Tessellate();
            double total = 0.0;

            for (int index = 1; index < points.Count; index++)
            {
                total += points[index - 1].DistanceTo(points[index]);
            }

            return total;
        }
        catch
        {
            return 0.0;
        }
    }

    /// <summary>
    /// Builds a normalized 2D polyline of the first bar position in the bar's own
    /// bending plane. X/Y are scaled uniformly into [0..1] so exported shape previews
    /// keep their proportions regardless of bar length.
    /// </summary>
    private static List<ShapePoint2D> ReadShapePoints2D(Rebar rebar)
    {
        var result = new List<ShapePoint2D>();

        try
        {
            IList<Curve> curves = rebar.GetCenterlineCurves(
                false,
                false,
                false,
                MultiplanarOption.IncludeOnlyPlanarCurves,
                0);

            if (curves is null || curves.Count == 0)
            {
                return result;
            }

            List<XYZ> points = CollectPolylinePoints(curves);
            if (points.Count < 2)
            {
                return result;
            }

            XYZ? axisU = FindFirstDirection(points);
            if (axisU is null)
            {
                return result;
            }

            XYZ? normal = FindPlaneNormal(points, axisU);
            if (normal is null)
            {
                return result;
            }

            XYZ axisV = normal.CrossProduct(axisU);
            if (axisV.GetLength() <= GeometryEpsilon)
            {
                return result;
            }

            axisV = axisV.Normalize();
            result.AddRange(ProjectAndNormalize(points, axisU, axisV));
        }
        catch
        {
            // Invalid or non-planar geometry simply produces no shape preview.
            result.Clear();
        }

        return result;
    }

    private static List<XYZ> CollectPolylinePoints(IList<Curve> curves)
    {
        var points = new List<XYZ>();

        foreach (Curve curve in curves)
        {
            if (curve is null)
            {
                continue;
            }

            IList<XYZ> tessellated;
            try
            {
                tessellated = curve.Tessellate();
            }
            catch
            {
                continue;
            }

            foreach (XYZ point in tessellated)
            {
                if (point is null)
                {
                    continue;
                }

                if (points.Count > 0 &&
                    points[^1].DistanceTo(point) <= MaxPolylineStepEpsilon)
                {
                    continue;
                }

                points.Add(point);
            }
        }

        return points;
    }

    private static XYZ? FindFirstDirection(List<XYZ> points)
    {
        XYZ origin = points[0];

        for (int index = 1; index < points.Count; index++)
        {
            XYZ delta = points[index] - origin;
            double length = delta.GetLength();
            if (length > GeometryEpsilon)
            {
                return delta.Multiply(1.0 / length);
            }
        }

        return null;
    }

    /// <summary>
    /// Finds a normal from the first segment pair that is not collinear. Falls back to
    /// a world axis when the bar is perfectly straight.
    /// </summary>
    private static XYZ? FindPlaneNormal(List<XYZ> points, XYZ axisU)
    {
        for (int index = 1; index < points.Count; index++)
        {
            XYZ segment = points[index] - points[0];
            if (segment.GetLength() <= GeometryEpsilon)
            {
                continue;
            }

            XYZ cross = axisU.CrossProduct(segment);
            if (cross.GetLength() > GeometryEpsilon)
            {
                return cross.Normalize();
            }
        }

        XYZ fallbackAxis = Math.Abs(axisU.Z) > 0.9 ? XYZ.BasisX : XYZ.BasisZ;
        XYZ fallbackNormal = axisU.CrossProduct(fallbackAxis);
        return fallbackNormal.GetLength() > GeometryEpsilon
            ? fallbackNormal.Normalize()
            : null;
    }

    private static List<ShapePoint2D> ProjectAndNormalize(
        List<XYZ> points,
        XYZ axisU,
        XYZ axisV)
    {
        var projected = new List<(double X, double Y)>(points.Count);

        double minX = double.PositiveInfinity;
        double minY = double.PositiveInfinity;
        double maxX = double.NegativeInfinity;
        double maxY = double.NegativeInfinity;

        foreach (XYZ point in points)
        {
            double x = point.DotProduct(axisU);
            double y = point.DotProduct(axisV);

            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);

            projected.Add((x, y));
        }

        double width = maxX - minX;
        double height = maxY - minY;
        double scale = Math.Max(width, height);

        if (scale <= GeometryEpsilon)
        {
            return [];
        }

        // Centre the shorter axis so the outline fills the unit square while the
        // aspect ratio stays intact.
        double offsetX = (scale - width) * 0.5;
        double offsetY = (scale - height) * 0.5;

        var result = new List<ShapePoint2D>(projected.Count);

        foreach ((double x, double y) in projected)
        {
            double normalizedX = (x - minX + offsetX) / scale;
            double normalizedY = (y - minY + offsetY) / scale;

            result.Add(new ShapePoint2D(
                Math.Clamp(normalizedX, 0.0, 1.0),
                Math.Clamp(normalizedY, 0.0, 1.0)));
        }

        return result;
    }

    private static double ReadDoubleParameter(Element? element, BuiltInParameter parameter)
    {
        try
        {
            Parameter? value = element?.get_Parameter(parameter);
            if (value is null || !value.HasValue || value.StorageType != StorageType.Double)
            {
                return 0.0;
            }

            double raw = value.AsDouble();
            return double.IsNaN(raw) || double.IsInfinity(raw) ? 0.0 : raw;
        }
        catch
        {
            return 0.0;
        }
    }

    private static string ReadStringParameter(Element? element, BuiltInParameter parameter)
    {
        try
        {
            Parameter? value = element?.get_Parameter(parameter);
            if (value is null ||
                !value.HasValue ||
                value.StorageType != StorageType.String)
            {
                return string.Empty;
            }

            return value.AsString() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }
}
