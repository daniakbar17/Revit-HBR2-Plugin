using System.Globalization;
using System.IO;
using System.Text;

namespace BoredpileRebarBuilder.Pierhead.Models;

/// <summary>
/// Build result for a single pierhead host.
/// </summary>
public sealed class PierheadPierResult
{
    public long HostId { get; set; }
    public string HostName { get; set; } = string.Empty;
    public string PierTag { get; set; } = string.Empty;
    public string PresetName { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public int DeletedSets { get; set; }
    public int CreatedSets { get; set; }
    public int VaryingSets { get; set; }
    public int CreatedBars { get; set; }
    public double EstimatedTotalKg { get; set; }
    public double MinCoverMm { get; set; }
    public long ElapsedMs { get; set; }
    public List<string> Warnings { get; set; } = new();
}

/// <summary>
/// Aggregated build report supporting both single-pierhead and 400+ pier batch runs.
/// </summary>
public sealed class PierheadBuildReport
{
    public List<PierheadPierResult> PierResults { get; set; } = new();
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public int DeletedSets { get; set; }
    public int CreatedSets { get; set; }
    public int VaryingSets { get; set; }
    public int CreatedBars { get; set; }
    public double EstimatedTotalKg { get; set; }
    public double MinCoverMm { get; set; }
    public long ElapsedMs { get; set; }
    public List<string> Warnings { get; set; } = new();

    public void AddPierResult(PierheadPierResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        PierResults.Add(result);
        RecomputeAggregates();
    }

    public void RecomputeAggregates()
    {
        if (PierResults.Count == 0)
            return;

        bool allSuccess = true;
        int deleted = 0;
        int createdSets = 0;
        int varyingSets = 0;
        int createdBars = 0;
        double totalKg = 0.0;
        double minCover = double.PositiveInfinity;
        long elapsed = 0;

        foreach (PierheadPierResult r in PierResults)
        {
            if (!r.Success)
                allSuccess = false;

            deleted += r.DeletedSets;
            createdSets += r.CreatedSets;
            varyingSets += r.VaryingSets;
            createdBars += r.CreatedBars;
            totalKg += r.EstimatedTotalKg;
            if (r.CreatedBars > 0 && r.MinCoverMm < minCover)
                minCover = r.MinCoverMm;
            elapsed += r.ElapsedMs;
        }

        Success = allSuccess;
        DeletedSets = deleted;
        CreatedSets = createdSets;
        VaryingSets = varyingSets;
        CreatedBars = createdBars;
        EstimatedTotalKg = totalKg;
        MinCoverMm = double.IsPositiveInfinity(minCover) ? 0.0 : minCover;
        ElapsedMs = elapsed;
    }

    public string FormatSummary()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Pierhead Build Report ({PierResults.Count} pier(s)) - {(Success ? "SUCCESS" : "FAILED")}");
        sb.AppendLine($"  Deleted Sets   : {DeletedSets}");
        sb.AppendLine($"  Created Sets   : {CreatedSets} (Varying: {VaryingSets})");
        sb.AppendLine($"  Created Bars   : {CreatedBars}");
        sb.AppendLine($"  Estimated Mass : {EstimatedTotalKg:F1} kg");
        sb.AppendLine($"  Min Clear Cover: {MinCoverMm:F1} mm");
        sb.AppendLine($"  Elapsed        : {ElapsedMs} ms");

        if (!string.IsNullOrWhiteSpace(ErrorMessage))
            sb.AppendLine($"  Error          : {ErrorMessage}");

        if (Warnings.Count > 0)
        {
            sb.AppendLine($"  Warnings ({Warnings.Count}):");
            foreach (string w in Warnings)
            {
                sb.AppendLine($"    - {w}");
            }
        }

        return sb.ToString();
    }

    public string ToCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine("HostId,HostName,PierTag,PresetName,Success,DeletedSets,CreatedSets,VaryingSets,CreatedBars,EstimatedTotalKg,MinCoverMm,ElapsedMs,ErrorMessage");

        foreach (PierheadPierResult r in PierResults)
        {
            sb.AppendLine(string.Join(",",
                r.HostId.ToString(CultureInfo.InvariantCulture),
                EscapeCsv(r.HostName),
                EscapeCsv(r.PierTag),
                EscapeCsv(r.PresetName),
                r.Success ? "true" : "false",
                r.DeletedSets.ToString(CultureInfo.InvariantCulture),
                r.CreatedSets.ToString(CultureInfo.InvariantCulture),
                r.VaryingSets.ToString(CultureInfo.InvariantCulture),
                r.CreatedBars.ToString(CultureInfo.InvariantCulture),
                r.EstimatedTotalKg.ToString("F2", CultureInfo.InvariantCulture),
                r.MinCoverMm.ToString("F2", CultureInfo.InvariantCulture),
                r.ElapsedMs.ToString(CultureInfo.InvariantCulture),
                EscapeCsv(r.ErrorMessage ?? string.Empty)));
        }

        return sb.ToString();
    }

    public void ExportCsv(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path cannot be empty.", nameof(filePath));

        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        File.WriteAllText(filePath, ToCsv(), Encoding.UTF8);
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}
