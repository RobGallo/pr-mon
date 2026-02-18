using Microsoft.Toolkit.Uwp.Notifications;
using PRMon.Models;

namespace PRMon.Services;

/// <summary>
/// Sends Windows toast notifications on PR stage transitions.
/// </summary>
public class NotificationService
{
    private static readonly Dictionary<PrStage, string> StageEmoji = new()
    {
        [PrStage.DraftWip] = "📝",
        [PrStage.Draft] = "📝",
        [PrStage.ReadyForReview] = "👀",
        [PrStage.CopilotReviewed] = "🤖",
        [PrStage.AllCommentsResolved] = "✅",
        [PrStage.WaitingOnCi] = "⏳",
        [PrStage.BlockedByErrors] = "🔴",
        [PrStage.OutOfDate] = "⚠️",
        [PrStage.ApprovedAndPassing] = "🚀",
        [PrStage.Completed] = "✔️"
    };

    public void SendTransitionNotification(StageTransition transition)
    {
        var emoji = StageEmoji.GetValueOrDefault(transition.ToStage, "ℹ️");
        var fromText = transition.IsNew ? "New" : $"Stage {(int)transition.FromStage!}: {transition.FromStageName}";

        try
        {
            new ToastContentBuilder()
                .AddText($"{emoji} PR #{transition.PullRequest.Number}: {transition.ToStageName}")
                .AddText(transition.PullRequest.Title)
                .AddText($"{fromText} → Stage {(int)transition.ToStage}: {transition.ToStageName}")
                .AddArgument("url", transition.PullRequest.Url)
                .Show();
        }
        catch
        {
            // Toast failures should never crash the app
        }
    }
}
