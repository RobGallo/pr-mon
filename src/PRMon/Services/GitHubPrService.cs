using Octokit;
using PRMon.Models;
using PullRequestInfo = PRMon.Models.PullRequestInfo;

namespace PRMon.Services;

/// <summary>
/// Fetches PR data from GitHub via the Octokit API.
/// </summary>
public class GitHubPrService
{
    private GitHubClient? _client;
    private string? _currentUserLogin;

    public bool IsAuthenticated => _client is not null;
    public string CurrentUserLogin => _currentUserLogin ?? string.Empty;

    public void Configure(string token)
    {
        _client = new GitHubClient(new ProductHeaderValue("PRMon"))
        {
            Credentials = new Credentials(token)
        };
    }

    public async Task InitializeUserAsync()
    {
        EnsureClient();
        var user = await _client!.User.Current();
        _currentUserLogin = user.Login;
    }

    /// <summary>
    /// Fetches all repositories accessible to the authenticated user.
    /// </summary>
    public async Task<IReadOnlyList<Repository>> GetRepositoriesAsync()
    {
        EnsureClient();
        return await _client!.Repository.GetAllForCurrent(new RepositoryRequest
        {
            Sort = RepositorySort.Updated,
            Direction = SortDirection.Descending
        });
    }

    /// <summary>
    /// Fetches all PRs relevant for monitoring in a given repo:
    /// - Open PRs authored by the current user
    /// - Open PRs authored by Copilot and assigned to the current user
    /// - Recently merged PRs (last 48 hours) from both sources
    /// </summary>
    public async Task<List<PullRequestInfo>> FetchAllRelevantPrsAsync(string owner, string repo)
    {
        EnsureClient();
        var result = new Dictionary<int, PullRequestInfo>();

        // 1. Get all open PRs (we'll filter client-side)
        var openPrs = await _client!.PullRequest.GetAllForRepository(owner, repo,
            new PullRequestRequest { State = ItemStateFilter.Open },
            new ApiOptions { PageSize = 100 });

        foreach (var pr in openPrs)
        {
            var isMyPr = string.Equals(pr.User?.Login, _currentUserLogin, StringComparison.OrdinalIgnoreCase);
            var isCopilotPr = pr.User?.Login?.Contains("copilot", StringComparison.OrdinalIgnoreCase) == true
                              || pr.User?.Login?.Contains("copilot-swe-agent", StringComparison.OrdinalIgnoreCase) == true;
            var isAssignedToMe = pr.Assignees?.Any(a =>
                string.Equals(a.Login, _currentUserLogin, StringComparison.OrdinalIgnoreCase)) == true;

            if (isMyPr || (isCopilotPr && isAssignedToMe))
            {
                var info = await BuildPullRequestInfoAsync(owner, repo, pr);
                result[pr.Number] = info;
            }
        }

        // 2. Get recently merged PRs (last 48 hours)
        var closedPrs = await _client!.PullRequest.GetAllForRepository(owner, repo,
            new PullRequestRequest { State = ItemStateFilter.Closed, SortProperty = PullRequestSort.Updated },
            new ApiOptions { PageSize = 50 });

        var twoDaysAgo = DateTimeOffset.UtcNow.AddDays(-2);
        foreach (var pr in closedPrs)
        {
            if (pr.MergedAt is null || pr.MergedAt < twoDaysAgo)
                continue;

            var isMyPr = string.Equals(pr.User?.Login, _currentUserLogin, StringComparison.OrdinalIgnoreCase);
            var isCopilotPr = pr.User?.Login?.Contains("copilot", StringComparison.OrdinalIgnoreCase) == true;
            var isAssignedToMe = pr.Assignees?.Any(a =>
                string.Equals(a.Login, _currentUserLogin, StringComparison.OrdinalIgnoreCase)) == true;

            if ((isMyPr || (isCopilotPr && isAssignedToMe)) && !result.ContainsKey(pr.Number))
            {
                var info = await BuildPullRequestInfoAsync(owner, repo, pr);
                result[pr.Number] = info;
            }
        }

        return result.Values.OrderBy(p => p.Number).ToList();
    }

    /// <summary>
    /// Posts a comment on a PR (used for /azp run in Stage 5).
    /// </summary>
    public async Task PostCommentAsync(string owner, string repo, int prNumber, string body)
    {
        EnsureClient();
        await _client!.Issue.Comment.Create(owner, repo, prNumber, body);
    }

    private async Task<PullRequestInfo> BuildPullRequestInfoAsync(string owner, string repo, Octokit.PullRequest pr)
    {
        // The list endpoint doesn't populate mergeable/mergeable_state fields.
        // Re-fetch the individual PR to get accurate merge status.
        Octokit.PullRequest fullPr;
        try
        {
            fullPr = await _client!.PullRequest.Get(owner, repo, pr.Number);
        }
        catch
        {
            fullPr = pr; // Fall back to the list data if individual fetch fails
        }

        var info = new PullRequestInfo
        {
            Id = fullPr.Id,
            Number = fullPr.Number,
            Title = fullPr.Title,
            Url = fullPr.HtmlUrl,
            AuthorLogin = fullPr.User?.Login ?? string.Empty,
            HeadRefName = fullPr.Head?.Ref ?? string.Empty,
            BaseRefName = fullPr.Base?.Ref ?? string.Empty,
            IsDraft = fullPr.Draft,
            State = fullPr.Merged ? "MERGED" : fullPr.State.StringValue.ToUpperInvariant(),
            ReviewDecision = null, // populated below from reviews
            MergeableState = fullPr.Mergeable == true ? "MERGEABLE" : fullPr.Mergeable == false ? "CONFLICTING" : "UNKNOWN",
            MergeStateStatus = fullPr.MergeableState?.StringValue?.ToUpperInvariant() ?? "UNKNOWN",
            ClosedAt = fullPr.ClosedAt,
            UpdatedAt = fullPr.UpdatedAt,
            RepositoryFullName = $"{owner}/{repo}"
        };

        // Fetch reviews
        try
        {
            var reviews = await _client!.PullRequest.Review.GetAll(owner, repo, pr.Number);
            info.Reviews = reviews.Select(r => new Models.ReviewInfo
            {
                AuthorLogin = r.User?.Login ?? string.Empty,
                IsBot = r.User?.Type == AccountType.Bot,
                State = r.State.StringValue.ToUpperInvariant()
            }).ToList();

            // Determine review decision from reviews
            var hasApproval = reviews.Any(r => r.State == PullRequestReviewState.Approved);
            var hasChangesRequested = reviews.Any(r => r.State == PullRequestReviewState.ChangesRequested);
            if (hasApproval && !hasChangesRequested) info.ReviewDecision = "APPROVED";
            else if (hasChangesRequested) info.ReviewDecision = "CHANGES_REQUESTED";
        }
        catch { /* Gracefully degrade if reviews can't be fetched */ }

        // Fetch check runs via REST API
        try
        {
            var checkRuns = await _client!.Check.Run.GetAllForReference(owner, repo, fullPr.Head?.Sha ?? string.Empty);
            info.CheckRuns = checkRuns.CheckRuns.Select(c => new Models.CheckRunInfo
            {
                Name = c.Name,
                Status = c.Status.StringValue.ToUpperInvariant(),
                Conclusion = c.Conclusion?.StringValue?.ToUpperInvariant()
            }).ToList();
        }
        catch { /* Gracefully degrade if checks can't be fetched */ }

        // Fetch review thread resolution state via GraphQL (REST API doesn't expose this)
        try
        {
            info.ReviewThreads = await FetchReviewThreadsViaGraphQlAsync(owner, repo, pr.Number);
        }
        catch { /* Gracefully degrade */ }

        return info;
    }

    /// <summary>
    /// Uses the gh CLI's GraphQL support to fetch review thread resolution state,
    /// which is not available through the REST API or Octokit.
    /// </summary>
    private static async Task<List<Models.ReviewThreadInfo>> FetchReviewThreadsViaGraphQlAsync(
        string owner, string repo, int prNumber)
    {
        var query = $$"""
        {
          repository(owner: "{{owner}}", name: "{{repo}}") {
            pullRequest(number: {{prNumber}}) {
              reviewThreads(first: 100) {
                nodes {
                  id
                  isResolved
                  comments(first: 1) {
                    nodes {
                      author {
                        login
                        ... on Bot { id }
                      }
                    }
                  }
                }
              }
            }
          }
        }
        """;

        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "gh",
            Arguments = $"api graphql -f query=\"{query.Replace("\"", "\\\"")}\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = System.Diagnostics.Process.Start(psi);
        if (process is null) return [];

        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();

        if (process.ExitCode != 0) return [];

        using var doc = System.Text.Json.JsonDocument.Parse(output);
        var nodes = doc.RootElement
            .GetProperty("data")
            .GetProperty("repository")
            .GetProperty("pullRequest")
            .GetProperty("reviewThreads")
            .GetProperty("nodes");

        var threads = new List<Models.ReviewThreadInfo>();
        foreach (var node in nodes.EnumerateArray())
        {
            var authorLogin = string.Empty;
            var isBot = false;
            if (node.TryGetProperty("comments", out var comments))
            {
                var commentNodes = comments.GetProperty("nodes");
                foreach (var comment in commentNodes.EnumerateArray())
                {
                    if (comment.TryGetProperty("author", out var author))
                    {
                        authorLogin = author.GetProperty("login").GetString() ?? string.Empty;
                        // If the author fragment matched "... on Bot", the "id" field will be present
                        isBot = author.TryGetProperty("id", out _)
                            || authorLogin.Contains("copilot", StringComparison.OrdinalIgnoreCase)
                            || authorLogin.EndsWith("[bot]", StringComparison.OrdinalIgnoreCase);
                    }
                    break; // only need the first comment
                }
            }

            threads.Add(new Models.ReviewThreadInfo
            {
                NodeId = node.GetProperty("id").GetString() ?? string.Empty,
                IsResolved = node.GetProperty("isResolved").GetBoolean(),
                AuthorLogin = authorLogin,
                IsBot = isBot
            });
        }

        return threads;
    }

    /// <summary>
    /// Resolves all unresolved review threads on a PR via GraphQL mutations.
    /// </summary>
    public static async Task<int> ResolveAllThreadsAsync(PullRequestInfo pr)
    {
        var unresolved = pr.ReviewThreads.Where(t => !t.IsResolved && !string.IsNullOrEmpty(t.NodeId)).ToList();
        var resolved = 0;

        foreach (var thread in unresolved)
        {
            var mutation = $$"""
            mutation {
              resolveReviewThread(input: { threadId: "{{thread.NodeId}}" }) {
                thread { isResolved }
              }
            }
            """;

            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "gh",
                Arguments = $"api graphql -f query=\"{mutation.Replace("\"", "\\\"\"")}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = System.Diagnostics.Process.Start(psi);
            if (process is null) continue;

            await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();

            if (process.ExitCode == 0)
            {
                thread.IsResolved = true;
                resolved++;
            }
        }

        return resolved;
    }

    /// <summary>
    /// Merges the base branch (e.g. main) into the PR's head branch to bring it up to date.
    /// Uses the GitHub merge API: POST /repos/{owner}/{repo}/merges
    /// </summary>
    public async Task MergeBaseIntoBranchAsync(PullRequestInfo pr)
    {
        EnsureClient();
        var parts = pr.RepositoryFullName.Split('/');
        var owner = parts[0];
        var repo = parts[1];

        await _client!.Repository.Merging.Create(owner, repo, new NewMerge(pr.HeadRefName, pr.BaseRefName)
        {
            CommitMessage = $"Merge {pr.BaseRefName} into {pr.HeadRefName}"
        });
    }

    private void EnsureClient()
    {
        if (_client is null)
            throw new InvalidOperationException("GitHub client is not configured. Call Configure() first.");
    }
}
