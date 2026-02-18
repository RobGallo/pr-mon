using System.Text.Json.Serialization;

namespace PRMon.Models;

/// <summary>
/// Persisted state for tracking PR stage transitions across monitoring cycles.
/// </summary>
public class MonitorState
{
    public Dictionary<string, PrState> Prs { get; set; } = new();
    public DateTimeOffset? LastRun { get; set; }
    public DateTimeOffset? LastSuccessfulFetch { get; set; }
}

public class PrState
{
    public int Number { get; set; }
    public PrStage Stage { get; set; }
    public string StageName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public DateTimeOffset LastSeen { get; set; }

    /// <summary>Actions already executed for this PR to prevent duplicates.</summary>
    public HashSet<string> CompletedActions { get; set; } = [];
}
