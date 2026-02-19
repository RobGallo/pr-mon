using PRMon.Models;

namespace PRMon.Services;

/// <summary>
/// Classifies a PR into one of the 10 lifecycle stages defined in SKILL.md.
/// Priority: Stage 7/8 override 4-6. Otherwise lowest number wins.
/// </summary>
public class PrLifecycleClassifier
{
    public void Classify(PullRequestInfo pr)
    {
        var (stage, name, comment, action, owner) = DetermineStage(pr);
        pr.Stage = stage;
        pr.StageName = name;
        pr.StageComment = comment;
        pr.NextAction = action;
        pr.ActionOwner = owner;
    }

    private (PrStage stage, string name, string comment, string action, string owner) DetermineStage(PullRequestInfo pr)
    {
        // Stage 10: Completed recently
        if (pr.State == "MERGED")
        {
            return (PrStage.Completed, "Completed", "Merged",
                "None", "-");
        }

        // Stage 7: Blocked by errors (high priority — overrides 4-6)
        var failedChecks = pr.CheckRuns
            .Where(c => c.Conclusion is "FAILURE" or "ERROR")
            .ToList();
        if (failedChecks.Count > 0)
        {
            var names = string.Join(", ", failedChecks.Select(c => c.Name));
            return (PrStage.BlockedByErrors, "Blocked by errors",
                $"FAILING: {names}",
                "Diagnose pipeline failure (Phase 2)", "Manual");
        }

        // Stage 8: Out-of-date (high priority — overrides 4-6)
        if (pr.MergeStateStatus == "BEHIND" || pr.MergeableState == "CONFLICTING")
        {
            var detail = pr.MergeableState == "CONFLICTING"
                ? "Merge conflict with main"
                : "Needs merge from main";
            return (PrStage.OutOfDate, "Out-of-date", detail,
                "Merge main into branch (Phase 2)", "Manual");
        }

        // Stage 1: Draft [WIP]
        if (pr.IsDraft && pr.Title.StartsWith("[WIP]", StringComparison.OrdinalIgnoreCase))
        {
            return (PrStage.DraftWip, "Draft [WIP]", "Work in progress",
                "Continue development", "You");
        }

        // Stage 2: Draft (no WIP)
        if (pr.IsDraft)
        {
            return (PrStage.Draft, "Draft", "Ready to assign to Copilot",
                "Assign to Copilot", "You");
        }

        // Check for Copilot review
        var hasCopilotReview = pr.Reviews.Any(r =>
            r.AuthorLogin.Contains("copilot", StringComparison.OrdinalIgnoreCase)
            || r.IsBot);

        // Stage 4: Copilot has reviewed (with unresolved comments)
        if (hasCopilotReview)
        {
            var unresolved = pr.ReviewThreads.Where(t => !t.IsResolved).ToList();
            if (unresolved.Count > 0)
            {
                var byAuthor = unresolved
                    .GroupBy(t => string.IsNullOrEmpty(t.AuthorLogin) ? "unknown" : t.AuthorLogin)
                    .Select(g => $"{g.Key} ({g.Count()})")
                    .ToList();
                var detail = string.Join(", ", byAuthor);
                return (PrStage.CopilotReviewed, "Copilot reviewed",
                    $"Unresolved: {detail}",
                    "Address review comments (Phase 2)", "Manual");
            }
        }

        // Stage 6: Waiting on CI
        // Stage 6: Waiting on CI — either visible pending checks, or GitHub reports BLOCKED
        // (required checks may not appear as check run objects until triggered)
        var pendingChecks = pr.CheckRuns
            .Where(c => c.Status is "IN_PROGRESS" or "QUEUED" or "WAITING"
                || (c.Status == "COMPLETED" && c.Conclusion is null))
            .ToList();
        var isBlocked = pr.MergeStateStatus is "BLOCKED";
        if (pendingChecks.Count > 0 || isBlocked)
        {
            string detail;
            if (pendingChecks.Count > 0)
            {
                var queued = pr.CheckRuns.Count(c => c.Status is "QUEUED" or "WAITING"
                    || (c.Status == "COMPLETED" && c.Conclusion is null));
                var inProgress = pr.CheckRuns.Count(c => c.Status == "IN_PROGRESS");
                var passing = pr.CheckRuns.Count(c => c.Status == "COMPLETED"
                    && c.Conclusion is "SUCCESS" or "SKIPPED" or "NEUTRAL");
                var parts = new List<string>();
                if (queued > 0) parts.Add($"{queued} pending");
                if (inProgress > 0) parts.Add($"{inProgress} in progress");
                if (passing > 0) parts.Add($"{passing} passing");
                detail = string.Join(", ", parts);
            }
            else
            {
                detail = "Required checks have not passed";
            }
            return (PrStage.WaitingOnCi, "Waiting for checks",
                detail,
                "Wait for checks to complete", "CI");
        }

        // Stage 9: Approved + passing (requires at least one completed check)
        if (pr.ReviewDecision == "APPROVED")
        {
            var allPass = pr.CheckRuns.Count > 0 &&
                          pr.CheckRuns.All(c => c.Conclusion is "SUCCESS" or "SKIPPED" or "NEUTRAL");
            if (allPass)
            {
                return (PrStage.ApprovedAndPassing, "Ready to merge",
                    "Approved, all checks passing",
                    "Merge PR (Phase 2)", "Manual");
            }
        }

        // Stage 5: All comments resolved
        if (pr.ReviewThreads.Count > 0 && pr.ReviewThreads.All(t => t.IsResolved))
        {
            var hasHumanReview = pr.Reviews.Any(r => !r.IsBot
                && !r.AuthorLogin.Contains("copilot", StringComparison.OrdinalIgnoreCase));

            if (hasHumanReview)
            {
                return (PrStage.AllCommentsResolved, "All resolved",
                    "All comments from humans and Copilot resolved",
                    "Get re-review", "You");
            }

            return (PrStage.AllCommentsResolved, "All resolved",
                "All Copilot comments resolved",
                "Get human review", "You");
        }

        // Stage 3: Ready for review (default for non-draft open PRs)
        return (PrStage.ReadyForReview, "Ready for review",
            "Awaiting first review",
            "Request review", "You");
    }
}
