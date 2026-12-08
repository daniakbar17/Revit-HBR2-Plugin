namespace BoredpileRebarBuilder.BridgeTools.Models;

public sealed class TaggingResult
{
    public int TotalCandidates { get; set; }
    public int MraCreated { get; set; }
    public int CategoryTagsCreated { get; set; }
    public int MraFallbackToCategory { get; set; }
    public int SkippedAlreadyTagged { get; set; }

    /// <summary>Number of candidates dropped because another rebar of the same Rebar Type was already chosen.</summary>
    public int SkippedDuplicateType { get; set; }
    public int SkippedUnsupported { get; set; }
    public int FailedCount { get; set; }

    public List<string> Warnings { get; } = new();
    public List<string> Errors { get; } = new();

    public int TotalPlaced => MraCreated + CategoryTagsCreated;
}
