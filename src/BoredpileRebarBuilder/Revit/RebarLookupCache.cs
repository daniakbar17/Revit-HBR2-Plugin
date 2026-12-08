using System.Diagnostics.CodeAnalysis;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.Revit;

/// <summary>
/// Caches RebarBarType, RebarShape, and RebarHookType elements from a Revit document by exact name.
/// </summary>
public sealed class RebarLookupCache
{
    private readonly Dictionary<string, RebarBarType> _barTypes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RebarShape> _shapes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RebarHookType> _hooks = new(StringComparer.Ordinal);

    public RebarLookupCache(Document doc)
    {
        ArgumentNullException.ThrowIfNull(doc);

        LoadByName(doc, _barTypes);
        LoadByName(doc, _shapes);
        LoadByName(doc, _hooks);
    }

    public void Reload(Document doc)
    {
        ArgumentNullException.ThrowIfNull(doc);
        _barTypes.Clear();
        _shapes.Clear();
        _hooks.Clear();
        LoadByName(doc, _barTypes);
        LoadByName(doc, _shapes);
        LoadByName(doc, _hooks);
    }

    private static void LoadByName<T>(Document doc, Dictionary<string, T> target) where T : Element
    {
        var collector = new FilteredElementCollector(doc).OfClass(typeof(T));
        foreach (Element el in collector)
        {
            if (el is T typed && !string.IsNullOrWhiteSpace(typed.Name))
            {
                target.TryAdd(typed.Name, typed);
            }
        }
    }

    public bool TryGetBarType(string name, [NotNullWhen(true)] out RebarBarType? barType) =>
        _barTypes.TryGetValue(name, out barType);

    public bool TryGetShape(string name, [NotNullWhen(true)] out RebarShape? shape) =>
        _shapes.TryGetValue(name, out shape);

    public bool TryGetHook(string name, [NotNullWhen(true)] out RebarHookType? hook) =>
        _hooks.TryGetValue(name, out hook);

    public DocumentRebarCatalog ToCatalog() => new()
    {
        BarTypeNames = _barTypes.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList(),
        ShapeNames = _shapes.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList(),
        HookTypeNames = _hooks.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList()
    };

    public List<string> ValidatePlan(CagePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var errors = new List<string>();
        var missingBarTypes = new HashSet<string>(StringComparer.Ordinal);
        var missingShapes = new HashSet<string>(StringComparer.Ordinal);
        var missingHooks = new HashSet<string>(StringComparer.Ordinal);

        void CheckBarType(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || !_barTypes.ContainsKey(name))
            {
                if (missingBarTypes.Add(name))
                    errors.Add($"RebarBarType '{name}' tidak ditemukan di dokumen.");
            }
        }

        void CheckShape(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || !_shapes.ContainsKey(name))
            {
                if (missingShapes.Add(name))
                    errors.Add($"RebarShape '{name}' tidak ditemukan di dokumen.");
            }
        }

        void CheckHook(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return;
            if (!_hooks.ContainsKey(name) && missingHooks.Add(name))
                errors.Add($"RebarHookType '{name}' tidak ditemukan di dokumen.");
        }

        foreach (MainBarPlan bar in plan.MainBars)
        {
            CheckBarType(bar.BarTypeName);
            CheckShape(bar.ShapeName);
        }

        foreach (SpiralPlan spiral in plan.Spirals)
        {
            CheckBarType(spiral.BarTypeName);
            CheckShape(spiral.ShapeName);
        }

        if (plan.StiffenerRing is not null)
        {
            CheckBarType(plan.StiffenerRing.BarTypeName);
            CheckShape(plan.StiffenerRing.ShapeName);
        }

        if (plan.PdaHeadStiffenerRing is not null)
        {
            CheckBarType(plan.PdaHeadStiffenerRing.BarTypeName);
            CheckShape(plan.PdaHeadStiffenerRing.ShapeName);
        }

        foreach (TopDowelPlan dowel in plan.TopDowels)
        {
            CheckBarType(dowel.BarTypeName);
            CheckShape(dowel.ShapeName);
            CheckHook(dowel.EndHookTypeName);
        }

        foreach (HeadMeshBarPlan meshBar in plan.HeadMeshBars)
        {
            CheckBarType(meshBar.BarTypeName);
            CheckShape(meshBar.ShapeName);
            CheckHook(meshBar.HookTypeName);
        }

        return errors;
    }

    public static void CollectPlanRequirements(
        CagePlan plan,
        out HashSet<string> barTypes,
        out HashSet<string> shapes,
        out HashSet<string> hooks)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var bt = new HashSet<string>(StringComparer.Ordinal);
        var sh = new HashSet<string>(StringComparer.Ordinal);
        var hk = new HashSet<string>(StringComparer.Ordinal);

        void AddBarType(string? n) { if (!string.IsNullOrWhiteSpace(n)) bt.Add(n); }
        void AddShape(string? n) { if (!string.IsNullOrWhiteSpace(n)) sh.Add(n); }
        void AddHook(string? n) { if (!string.IsNullOrWhiteSpace(n)) hk.Add(n); }

        foreach (MainBarPlan bar in plan.MainBars)
        {
            AddBarType(bar.BarTypeName);
            AddShape(bar.ShapeName);
        }

        foreach (SpiralPlan spiral in plan.Spirals)
        {
            AddBarType(spiral.BarTypeName);
            AddShape(spiral.ShapeName);
        }

        if (plan.StiffenerRing is not null)
        {
            AddBarType(plan.StiffenerRing.BarTypeName);
            AddShape(plan.StiffenerRing.ShapeName);
        }

        if (plan.PdaHeadStiffenerRing is not null)
        {
            AddBarType(plan.PdaHeadStiffenerRing.BarTypeName);
            AddShape(plan.PdaHeadStiffenerRing.ShapeName);
        }

        foreach (TopDowelPlan dowel in plan.TopDowels)
        {
            AddBarType(dowel.BarTypeName);
            AddShape(dowel.ShapeName);
            AddHook(dowel.EndHookTypeName);
        }

        foreach (HeadMeshBarPlan meshBar in plan.HeadMeshBars)
        {
            AddBarType(meshBar.BarTypeName);
            AddShape(meshBar.ShapeName);
            AddHook(meshBar.HookTypeName);
        }

        barTypes = bt;
        shapes = sh;
        hooks = hk;
    }
}
