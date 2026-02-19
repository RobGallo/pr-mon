namespace PRMon.Models;

/// <summary>
/// Represents a GitHub PR with its current lifecycle classification.
/// </summary>
public class PullRequestInfo
{
    public long Id { get; set; }
    public int Number { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string AuthorLogin { get; set; } = string.Empty;
    public string HeadRefName { get; set; } = string.Empty;
    public string BaseRefName { get; set; } = string.Empty;
    public bool IsDraft { get; set; }
    public string State { get; set; } = string.Empty; // OPEN, MERGED, CLOSED
    public string? ReviewDecision { get; set; } // APPROVED, CHANGES_REQUESTED, REVIEW_REQUIRED, null
    public string? MergeableState { get; set; } // MERGEABLE, CONFLICTING, UNKNOWN
    public string? MergeStateStatus { get; set; } // BEHIND, CLEAN, DIRTY, etc.
    public DateTimeOffset? ClosedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Repository in "owner/repo" format. Supports future multi-repo.</summary>
    public string RepositoryFullName { get; set; } = string.Empty;

    // Classification results
    public PrStage Stage { get; set; }
    public string StageName { get; set; } = string.Empty;
    public string StageComment { get; set; } = string.Empty;
    public string NextAction { get; set; } = string.Empty;
    public string ActionOwner { get; set; } = string.Empty;

    // Review / check details
    public List<ReviewInfo> Reviews { get; set; } = [];
    public List<ReviewThreadInfo> ReviewThreads { get; set; } = [];
    public List<CheckRunInfo> CheckRuns { get; set; } = [];
}

public class ReviewInfo
{
    public string AuthorLogin { get; set; } = string.Empty;
    public bool IsBot { get; set; }
    public string State { get; set; } = string.Empty; // APPROVED, CHANGES_REQUESTED, COMMENTED
}

public class ReviewThreadInfo
{
    public string NodeId { get; set; } = string.Empty;
    public bool IsResolved { get; set; }
    public string AuthorLogin { get; set; } = string.Empty;
    public bool IsBot { get; set; }
}

public class CheckRunInfo
{
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;   // QUEUED, IN_PROGRESS, COMPLETED
    public string? Conclusion { get; set; }               // SUCCESS, FAILURE, ERROR, SKIPPED, NEUTRAL
}
