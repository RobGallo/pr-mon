using PRMon.Models;

namespace PRMon.Services;

/// <summary>
/// Shared observable state that the Blazor UI subscribes to.
/// Updated by the background service, consumed by Razor components.
/// </summary>
public class MonitorViewModel
{
    private readonly object _lock = new();

    public List<PullRequestInfo> ActivePrs { get; private set; } = [];
    public List<PullRequestInfo> CompletedPrs { get; private set; } = [];
    public List<StageTransition> RecentTransitions { get; private set; } = [];

    public string? ErrorMessage { get; private set; }
    public DateTimeOffset? LastSuccessfulFetch { get; private set; }
    public bool IsMonitoring { get; private set; }
    public bool IsPaused { get; set; }
    public bool IsAuthenticated { get; set; }
    public string CurrentUser { get; set; } = string.Empty;
    public string? SelectedRepo { get; set; }

    /// <summary>Fired when any property changes so Blazor can re-render.</summary>
    public event Action? OnChange;

    public void UpdatePrs(List<PullRequestInfo> all, List<StageTransition> transitions)
    {
        lock (_lock)
        {
            ActivePrs = all.Where(p => p.Stage != PrStage.Completed).OrderBy(p => (int)p.Stage).ToList();
            CompletedPrs = all.Where(p => p.Stage == PrStage.Completed).ToList();

            // Keep last 50 transitions
            RecentTransitions = transitions
                .Concat(RecentTransitions)
                .Take(50)
                .ToList();

            LastSuccessfulFetch = DateTimeOffset.Now;
            ErrorMessage = null;
        }
        NotifyChanged();
    }

    public void SetError(string message)
    {
        ErrorMessage = message;
        NotifyChanged();
    }

    public void ClearError()
    {
        ErrorMessage = null;
        NotifyChanged();
    }

    public void SetMonitoring(bool monitoring)
    {
        IsMonitoring = monitoring;
        NotifyChanged();
    }

    private void NotifyChanged() => OnChange?.Invoke();
}
