namespace PRMon.Models;

/// <summary>
/// The 10 lifecycle stages a PR can be in, matching the SKILL.md specification.
/// Lower numeric value = higher priority (except stages 7/8 override 4-6).
/// </summary>
public enum PrStage
{
    /// <summary>Stage 1: isDraft && title starts with "[WIP]"</summary>
    DraftWip = 1,

    /// <summary>Stage 2: isDraft && title does NOT start with "[WIP]"</summary>
    Draft = 2,

    /// <summary>Stage 3: Not draft, no review decision, no Copilot review</summary>
    ReadyForReview = 3,

    /// <summary>Stage 4: Reviews array contains a review from copilot or app/copilot</summary>
    CopilotReviewed = 4,

    /// <summary>Stage 5: All review threads resolved, not yet approved</summary>
    AllCommentsResolved = 5,

    /// <summary>Stage 6: statusCheckRollup has PENDING checks</summary>
    WaitingOnCi = 6,

    /// <summary>Stage 7: statusCheckRollup has FAILURE or ERROR</summary>
    BlockedByErrors = 7,

    /// <summary>Stage 8: mergeStateStatus == BEHIND or mergeable == CONFLICTING</summary>
    OutOfDate = 8,

    /// <summary>Stage 9: reviewDecision == APPROVED && all checks pass</summary>
    ApprovedAndPassing = 9,

    /// <summary>Stage 10: state == MERGED && closedAt within last 48 hours</summary>
    Completed = 10
}
