using Autodesk.Revit.DB;
using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.Revit;

/// <summary>
/// Creates or updates Revit 3D view parameter filters ("Rebar_&lt;Mark&gt;") based on REBAR_ELEM_SCHEDULE_MARK
/// and applies per-mark RGB overrides.
/// </summary>
public static class Rebar3DFilterService
{
    public static void Apply3DColorFilters(
        Document doc,
        IEnumerable<View3D> views3D,
        IEnumerable<RebarMarkConfig> marks)
    {
        var viewList = views3D.Where(v => v is not null && !v.IsTemplate).ToList();
        if (viewList.Count == 0)
            return;

        var activeMarks = marks.Where(m => m.Enabled && !string.IsNullOrWhiteSpace(m.Mark)).ToList();
        if (activeMarks.Count == 0)
            return;

        ElementId solidFillId = new FilteredElementCollector(doc)
            .OfClass(typeof(FillPatternElement))
            .Cast<FillPatternElement>()
            .FirstOrDefault(fp => fp.GetFillPattern().IsSolidFill && fp.GetFillPattern().Target == FillPatternTarget.Drafting)
            ?.Id ?? ElementId.InvalidElementId;

        var existingFilters = new FilteredElementCollector(doc)
            .OfClass(typeof(ParameterFilterElement))
            .Cast<ParameterFilterElement>()
            .ToDictionary(f => f.Name, f => f, StringComparer.OrdinalIgnoreCase);

        var rebarCats = new List<ElementId> { new ElementId(BuiltInCategory.OST_Rebar) };
        var scheduleMarkParamId = new ElementId(BuiltInParameter.REBAR_ELEM_SCHEDULE_MARK);

        foreach (RebarMarkConfig mc in activeMarks)
        {
            string filterName = "Rebar_" + mc.Mark;
            var rule = ParameterFilterRuleFactory.CreateEqualsRule(scheduleMarkParamId, mc.Mark);
            var elemFilter = new ElementParameterFilter(rule);

            if (!existingFilters.TryGetValue(filterName, out ParameterFilterElement? filter))
            {
                filter = ParameterFilterElement.Create(doc, filterName, rebarCats, elemFilter);
                existingFilters[filterName] = filter;
            }
            else
            {
                filter.SetElementFilter(elemFilter);
            }

            var ogs = new OverrideGraphicSettings();
            var color = new Color(mc.ColorR, mc.ColorG, mc.ColorB);
            ogs.SetProjectionLineColor(color);
            ogs.SetSurfaceForegroundPatternColor(color);
            if (solidFillId != ElementId.InvalidElementId)
                ogs.SetSurfaceForegroundPatternId(solidFillId);

            foreach (View3D v3d in viewList)
            {
                try
                {
                    v3d.SetFilterOverrides(filter.Id, ogs);
                    v3d.SetFilterVisibility(filter.Id, true);
                }
                catch
                {
                    // Ignore if view template locks filters on this View3D
                }
            }
        }
    }
}
