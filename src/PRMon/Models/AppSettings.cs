namespace PRMon.Models;

/// <summary>
/// Application settings persisted to %APPDATA%/PRMon/settings.json
/// </summary>
public class AppSettings
{
    public string? SelectedRepoOwner { get; set; }
    public string? SelectedRepoName { get; set; }
    public int PollingIntervalMinutes { get; set; } = 15;

    public string? SelectedRepoFullName =>
        SelectedRepoOwner is not null && SelectedRepoName is not null
            ? $"{SelectedRepoOwner}/{SelectedRepoName}"
            : null;
}
