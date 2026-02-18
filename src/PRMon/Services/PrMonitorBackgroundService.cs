using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PRMon.Models;

namespace PRMon.Services;

/// <summary>
/// Background service that runs the PR monitoring loop on a periodic timer.
/// Fetches PRs, classifies stages, detects transitions, fires notifications,
/// and sends toast notifications on stage transitions.
/// </summary>
public class PrMonitorBackgroundService : BackgroundService
{
    private readonly GitHubPrService _github;
    private readonly PrLifecycleClassifier _classifier;
    private readonly StateService _stateService;
    private readonly NotificationService _notifications;
    private readonly MonitorViewModel _viewModel;
    private readonly ILogger<PrMonitorBackgroundService> _logger;

    private MonitorState _state = new();
    private AppSettings _settings = new();
    private PeriodicTimer? _timer;

    public PrMonitorBackgroundService(
        GitHubPrService github,
        PrLifecycleClassifier classifier,
        StateService stateService,
        NotificationService notifications,
        MonitorViewModel viewModel,
        ILogger<PrMonitorBackgroundService> logger)
    {
        _github = github;
        _classifier = classifier;
        _stateService = stateService;
        _notifications = notifications;
        _viewModel = viewModel;
        _logger = logger;
    }

    /// <summary>
    /// Updates the polling interval and selected repo from settings.
    /// Called when settings change in the UI.
    /// </summary>
    public void ApplySettings(AppSettings settings)
    {
        _settings = settings;
        // Reset the timer with new interval
        _timer?.Dispose();
        _timer = new PeriodicTimer(TimeSpan.FromMinutes(settings.PollingIntervalMinutes));
    }

    /// <summary>
    /// Triggers an immediate monitoring cycle (used by the "Refresh Now" button).
    /// </summary>
    public async Task RunCycleNowAsync()
    {
        if (_settings.SelectedRepoFullName is null)
            return;
        await RunMonitoringCycleAsync(CancellationToken.None);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _state = await _stateService.LoadStateAsync();
        _settings = await _stateService.LoadSettingsAsync();

        // Wait until auth and repo selection are complete
        while (!_viewModel.IsAuthenticated || _settings.SelectedRepoFullName is null)
        {
            await Task.Delay(1000, stoppingToken);
            _settings = await _stateService.LoadSettingsAsync();
        }

        _viewModel.SetMonitoring(true);

        // Run first cycle immediately
        await RunMonitoringCycleAsync(stoppingToken);

        // Then loop on the timer
        _timer = new PeriodicTimer(TimeSpan.FromMinutes(_settings.PollingIntervalMinutes));

        while (await _timer.WaitForNextTickAsync(stoppingToken))
        {
            if (_viewModel.IsPaused)
                continue;

            _settings = await _stateService.LoadSettingsAsync();
            if (_settings.SelectedRepoFullName is null)
                continue;

            await RunMonitoringCycleAsync(stoppingToken);
        }
    }

    private async Task RunMonitoringCycleAsync(CancellationToken ct)
    {
        try
        {
            _logger.LogInformation("Starting monitoring cycle for {Repo}", _settings.SelectedRepoFullName);

            var owner = _settings.SelectedRepoOwner!;
            var repo = _settings.SelectedRepoName!;

            // Step 2: Fetch all relevant PRs
            var allPrs = await _github.FetchAllRelevantPrsAsync(owner, repo);

            // Step 3: Classify each PR
            foreach (var pr in allPrs)
            {
                _classifier.Classify(pr);
            }

            // Step 4: Detect transitions
            var transitions = DetectTransitions(allPrs);

            // Step 5-6: Execute actions + send notifications
            foreach (var transition in transitions)
            {
                // Send toast notification
                _notifications.SendTransitionNotification(transition);

                // Update state
                var key = transition.PullRequest.Number.ToString();
                _state.Prs[key] = new PrState
                {
                    Number = transition.PullRequest.Number,
                    Stage = transition.ToStage,
                    StageName = transition.ToStageName,
                    Title = transition.PullRequest.Title,
                    Url = transition.PullRequest.Url,
                    LastSeen = DateTimeOffset.Now
                };
            }

            // Update state for non-transitioning PRs too
            foreach (var pr in allPrs)
            {
                var key = pr.Number.ToString();
                if (!_state.Prs.ContainsKey(key) ||
                    _state.Prs[key].Stage == pr.Stage)
                {
                    _state.Prs[key] = new PrState
                    {
                        Number = pr.Number,
                        Stage = pr.Stage,
                        StageName = pr.StageName,
                        Title = pr.Title,
                        Url = pr.Url,
                        LastSeen = DateTimeOffset.Now
                    };
                }
            }

            // Step 8: Save state
            _state.LastRun = DateTimeOffset.Now;
            _state.LastSuccessfulFetch = DateTimeOffset.Now;
            await _stateService.SaveStateAsync(_state);

            // Update the view model for the Blazor UI
            _viewModel.UpdatePrs(allPrs, transitions);

            _logger.LogInformation("Monitoring cycle complete. {Count} PRs, {Transitions} transitions",
                allPrs.Count, transitions.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during monitoring cycle");
            _viewModel.SetError($"Fetch failed: {ex.Message}. Last successful fetch: {_state.LastSuccessfulFetch:g}");
        }
    }

    private List<StageTransition> DetectTransitions(List<PullRequestInfo> allPrs)
    {
        var transitions = new List<StageTransition>();

        foreach (var pr in allPrs)
        {
            var key = pr.Number.ToString();
            var previous = _state.Prs.GetValueOrDefault(key);

            if (previous is null || previous.Stage != pr.Stage)
            {
                transitions.Add(new StageTransition
                {
                    PullRequest = pr,
                    FromStage = previous?.Stage,
                    ToStage = pr.Stage,
                    FromStageName = previous?.StageName ?? string.Empty,
                    ToStageName = pr.StageName,
                    DetectedAt = DateTimeOffset.Now
                });
            }
        }

        return transitions;
    }

}
