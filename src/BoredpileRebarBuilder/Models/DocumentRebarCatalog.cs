namespace BoredpileRebarBuilder.Models;

/// <summary>
/// Available rebar bar types, shapes, and hook types discovered in the active Revit document.
/// </summary>
public sealed class DocumentRebarCatalog
{
    public List<string> BarTypeNames { get; set; } = new();
    public List<string> ShapeNames { get; set; } = new();
    public List<string> HookTypeNames { get; set; } = new();

    public static DocumentRebarCatalog CreateDefaultSample() => new()
    {
        BarTypeNames = new List<string> { "B1", "B1a", "B1b", "B2", "B2a", "B2b", "B2c", "B2d", "B3", "B5", "B6" },
        ShapeNames = new List<string> { "M_00", "M_02", "M_SP", "M_T3", "M_T10" },
        HookTypeNames = new List<string> { "Standard - 180 deg.", "Standard - 90 deg." }
    };
}
