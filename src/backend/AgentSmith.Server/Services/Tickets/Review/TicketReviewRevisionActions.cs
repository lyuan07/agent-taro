using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Reviews;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Rework;

namespace AgentSmith.Server.Services.Tickets.Review;

public sealed class TicketReviewRevisionActions(
    AgentSmithConfig config,
    TicketDetailReader details,
    ISourceProviderFactory sources,
    IReworkNudges nudges,
    PrReviewRecordRefresh refresh)
{
    public async Task<TicketReviewActionView?> RequestAsync(
        string projectName, string ticketId, string feedback, CancellationToken cancellationToken)
    {
        if (!config.Projects.TryGetValue(projectName, out var project)) return null;
        if (!project.Review.ManualApproval) return Failed("Manual approval is not enabled for this project.");
        var trimmed = feedback.Trim();
        if (trimmed.Length == 0) return Failed("Feedback is required.");
        if (trimmed.Length > 4000) return Failed("Feedback must be 4,000 characters or fewer.");
        var detail = await details.ReadAsync(projectName, ticketId, cancellationToken);
        if (detail is null) return null;
        var open = OpenPullRequests(detail);
        if (open.Count == 0) return Failed("There is no open pull request to revise.");
        foreach (var pullRequest in open)
        {
            var repo = FindRepo(project, pullRequest.Repo);
            if (repo is null || sources.Create(repo) is not IPrCommentProvider comments)
                return Failed($"Repository '{pullRequest.Repo}' cannot receive review feedback.");
            await comments.PostCommentAsync(pullRequest.Number, "/agent-taro\n\n" + trimmed, cancellationToken);
            await nudges.EnqueueAsync(new(projectName, ticketId, ReworkNudgeOrigin.PullRequest, pullRequest.Url), cancellationToken);
        }
        return new(true, "Revision queued.");
    }

    public async Task<TicketReviewActionView?> RestoreAsync(
        string projectName, string ticketId, string repoName, string commitSha, CancellationToken cancellationToken)
    {
        if (!config.Projects.TryGetValue(projectName, out var project)) return null;
        if (!project.Review.ManualApproval) return Failed("Manual approval is not enabled for this project.");
        var detail = await details.ReadAsync(projectName, ticketId, cancellationToken);
        if (detail is null) return null;
        var pullRequest = OpenPullRequests(detail).FirstOrDefault(pr =>
            string.Equals(pr.Repo, repoName, StringComparison.OrdinalIgnoreCase));
        if (pullRequest is null) return Failed($"There is no open pull request for '{repoName}'.");
        var repo = FindRepo(project, repoName);
        if (repo is null || sources.Create(repo) is not IReviewBranchHistoryProvider history)
            return Failed($"Repository '{repoName}' does not support version restore.");
        var result = await history.RestoreVersionAsync(pullRequest.Url, commitSha.Trim(), cancellationToken);
        if (!result.Written) return Failed(result.Error ?? "The version could not be restored.");
        await refresh.RefreshAsync(project, ticketId, null, cancellationToken);
        return new(true, "Version restored. Review the preview before approving.");
    }

    private static RepoConnection? FindRepo(ResolvedProject project, string name) =>
        project.Repos.FirstOrDefault(repo => string.Equals(repo.Name, name, StringComparison.OrdinalIgnoreCase));

    private static IReadOnlyList<TicketPullRequestView> OpenPullRequests(TicketDetailView detail) =>
        [.. detail.Summary.PullRequests.Where(pr => pr.State == PrReviewStates.Open)];

    private static TicketReviewActionView Failed(string message) => new(false, message);
}
