using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Reviews;
using AgentSmith.Infrastructure.Models;
using Microsoft.Extensions.Logging;
using Octokit;

namespace AgentSmith.Infrastructure.Services.Providers.Source;

public sealed class GitHubReviewBranchHistory(
    GitHubRepoAddress address, IGitHubClientFactory clients, string token, ILogger logger)
{
    public async Task<IReadOnlyList<ReviewBranchVersion>> ListAsync(
        string pullRequestUrl, CancellationToken cancellationToken)
    {
        var number = Number(pullRequestUrl);
        var client = clients.Create(address, token);
        var pullRequest = await client.PullRequest.Get(address.Owner, address.Repo, number);
        var commits = await client.PullRequest.Commits(address.Owner, address.Repo, number);
        return [.. commits.Select(commit => new ReviewBranchVersion(
            commit.Sha,
            FirstLine(commit.Commit.Message),
            commit.Commit.Author.Date,
            commit.Author?.Login ?? commit.Commit.Author.Name,
            string.Equals(commit.Sha, pullRequest.Head.Sha, StringComparison.OrdinalIgnoreCase)))];
    }

    public async Task<BranchWriteResult> RestoreAsync(
        string pullRequestUrl, string commitSha, CancellationToken cancellationToken)
    {
        var number = Number(pullRequestUrl);
        var client = clients.Create(address, token);
        try
        {
            var pullRequest = await client.PullRequest.Get(address.Owner, address.Repo, number);
            if (!string.Equals(pullRequest.Head.Repository?.FullName, address.FullName, StringComparison.OrdinalIgnoreCase))
                return BranchWriteResult.Failed("The pull request branch is not in the configured repository.");

            var commits = await client.PullRequest.Commits(address.Owner, address.Repo, number);
            if (!commits.Any(commit => string.Equals(commit.Sha, commitSha, StringComparison.OrdinalIgnoreCase)))
                return BranchWriteResult.Failed("That version does not belong to this pull request.");

            var selected = await client.Git.Commit.Get(address.Owner, address.Repo, commitSha);
            var current = await client.Git.Commit.Get(address.Owner, address.Repo, pullRequest.Head.Sha);
            if (string.Equals(selected.Tree.Sha, current.Tree.Sha, StringComparison.OrdinalIgnoreCase))
                return BranchWriteResult.Ok(pullRequest.Head.Sha);

            var restored = await client.Git.Commit.Create(address.Owner, address.Repo,
                new NewCommit($"Restore review version {commitSha[..Math.Min(7, commitSha.Length)]}",
                    selected.Tree.Sha, pullRequest.Head.Sha));
            await client.Git.Reference.Update(address.Owner, address.Repo, $"heads/{pullRequest.Head.Ref}",
                new ReferenceUpdate(restored.Sha, force: false));
            logger.LogInformation("{Repo}: restored PR #{PullRequest} to {Version} as {Commit}",
                address.FullName, number, commitSha, restored.Sha);
            return BranchWriteResult.Ok(restored.Sha);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "{Repo}: restoring PR version failed", address.FullName);
            return BranchWriteResult.Failed(ex.Message.Split('\n', 2)[0].Trim());
        }
    }

    private static int Number(string pullRequestUrl)
    {
        var segment = new Uri(pullRequestUrl).Segments.Last().Trim('/');
        return int.TryParse(segment, out var number)
            ? number
            : throw new ArgumentException("Pull request URL has no numeric identifier.", nameof(pullRequestUrl));
    }

    private static string FirstLine(string value) => value.Split('\n', 2)[0].Trim();
}
