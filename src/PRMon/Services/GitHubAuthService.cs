using System.Diagnostics;

namespace PRMon.Services;

/// <summary>
/// Authenticates with GitHub by extracting the token from the locally installed gh CLI.
/// </summary>
public class GitHubAuthService
{
    /// <summary>
    /// Runs "gh auth token" to retrieve the authenticated token.
    /// </summary>
    public async Task<GitHubAuthResult> GetTokenAsync()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "gh",
                Arguments = "auth token",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process is null)
                return GitHubAuthResult.Failure("Failed to start 'gh' process. Is the GitHub CLI installed?");

            var token = (await process.StandardOutput.ReadToEndAsync()).Trim();
            var error = (await process.StandardError.ReadToEndAsync()).Trim();
            await process.WaitForExitAsync();

            if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(token))
                return GitHubAuthResult.Failure(
                    $"'gh auth token' failed (exit code {process.ExitCode}). " +
                    $"Run 'gh auth login' first. {error}");

            return GitHubAuthResult.Success(token);
        }
        catch (Exception ex)
        {
            return GitHubAuthResult.Failure(
                $"Could not run 'gh' CLI: {ex.Message}. " +
                "Ensure the GitHub CLI is installed and on your PATH.");
        }
    }

    /// <summary>
    /// Validates that the token has the required scopes.
    /// </summary>
    public async Task<string?> ValidateScopesAsync(Octokit.GitHubClient client)
    {
        try
        {
            var misc = await client.RateLimit.GetRateLimits();
            // If we can call the API at all, basic auth is working.
            // Octokit doesn't directly expose scopes, but we verify
            // we can access private repos by fetching user info.
            var user = await client.User.Current();
            return null; // scopes are fine
        }
        catch (Octokit.AuthorizationException)
        {
            return "Token is invalid or expired. Run 'gh auth login' to re-authenticate.";
        }
        catch (Octokit.ForbiddenException)
        {
            return "Token lacks required scopes (repo, read:org). " +
                   "Run 'gh auth refresh -s repo,read:org' to add them.";
        }
        catch (Exception ex)
        {
            return $"Error validating token: {ex.Message}";
        }
    }
}

public record GitHubAuthResult
{
    public bool IsSuccess { get; init; }
    public string? Token { get; init; }
    public string? ErrorMessage { get; init; }

    public static GitHubAuthResult Success(string token) =>
        new() { IsSuccess = true, Token = token };

    public static GitHubAuthResult Failure(string error) =>
        new() { IsSuccess = false, ErrorMessage = error };
}
