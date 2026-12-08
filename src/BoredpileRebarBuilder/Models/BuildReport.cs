namespace BoredpileRebarBuilder.Models;

public sealed class BuildReport
{
    public long HostId { get; set; }
    public string HostName { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public int DeletedOldSets { get; set; }
    public int CreatedSets { get; set; }
    public int TotalBars { get; set; }
    public double MaxSpiralCenterErrorXY_mm { get; set; }
    public double MinDowelToMainDist_mm { get; set; }
    public double MaxDowelToMainDist_mm { get; set; }
    public Dictionary<string, int> CreatedByType { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}
