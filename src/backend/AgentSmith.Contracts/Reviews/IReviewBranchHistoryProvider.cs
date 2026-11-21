using AgentSmith.Contracts.Providers;

namespace AgentSmith.Contracts.Reviews;

public sealed record ReviewBranchVersion(
    string Sha,
    string Message,
    DateTimeOffset At,
    string? Author,
    bool Current);

/// <summary>Reads and restores versions that belong to one pull request branch.</summary>
public interface IReviewBranchHistoryProvider
{
    Task<IReadOnlyList<ReviewBranchVersion>> ListVersionsAsync(
        string pullRequestUrl, CancellationToken cancellationToken);

    /// <summary>
    /// Restores the selected pull-request commit as a new commit on the same branch.
    /// History is preserved; the branch is never force-pushed.
    /// </summary>
    Task<BranchWriteResult> RestoreVersionAsync(
        string pullRequestUrl, string commitSha, CancellationToken cancellationToken);
}
