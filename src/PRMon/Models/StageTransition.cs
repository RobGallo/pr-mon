namespace PRMon.Models;

/// <summary>
/// Represents a detected stage transition for a PR.
/// </summary>
public class StageTransition
{
    public PullRequestInfo PullRequest { get; set; } = null!;
    public PrStage? FromStage { get; set; }
    public PrStage ToStage { get; set; }
    public string FromStageName { get; set; } = string.Empty;
    public string ToStageName { get; set; } = string.Empty;
    public bool IsNew => FromStage is null;
    public DateTimeOffset DetectedAt { get; set; } = DateTimeOffset.Now;
}
