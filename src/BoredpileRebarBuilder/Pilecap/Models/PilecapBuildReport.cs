namespace BoredpileRebarBuilder.Pilecap.Models;

public sealed class PilecapBuildReport
{
    public long HostId { get; set; }
    public string HostName { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public int DeletedOldSets { get; set; }
    public int CreatedSets { get; set; }
    public int TotalBars { get; set; }
    public int ExpectedSets { get; set; }
    public int ExpectedBars { get; set; }
    public Dictionary<string, int> CreatedByType { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}
