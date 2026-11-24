using AgentSmith.Application.Services.Lifecycle;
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

public sealed class TicketReviewApproval(
    AgentSmithConfig config,
    TicketDetailReader details,
    ISourceProviderFactory sources,
    ITicketProviderFactory tickets,
    ITicketStatusTransitionerFactory transitioners,
    TicketLifecycle lifecycle,
    StaticSitePublisher publisher,
    PrReviewRecordRefresh refresh,
    ILogger<TicketReviewApproval> logger)
{
    public async Task<TicketReviewActionView?> ApproveAsync(
        string projectName, string ticketId, CancellationToken cancellationToken)
    {
        if (!config.Projects.TryGetValue(projectName, out var project)) return null;
        if (!project.Review.ManualApproval) return Failed("Manual approval is not enabled for this project.");
        var detail = await details.ReadAsync(projectName, ticketId, cancellationToken);
        if (detail is null) return null;
        var latest = detail.Attempts.LastOrDefault();
        if (latest is null || latest.Status != RunStatuses.Success)
            return Failed("Only the newest successful attempt can be approved.");
        var open = detail.Summary.PullRequests.Where(pr => pr.State == PrReviewStates.Open).ToList();
        if (open.Count == 0) return Failed("There is no open pull request to approve.");
        foreach (var pullRequest in open)
        {
            var repo = project.Repos.FirstOrDefault(item =>
                string.Equals(item.Name, pullRequest.Repo, StringComparison.OrdinalIgnoreCase));
            if (repo is null) return Failed($"Repository '{pullRequest.Repo}' is not configured.");
            var completion = await sources.Create(repo).CompletePullRequestAsync(
                pullRequest.Url, new(detail.Branch), cancellationToken);
            if (completion.Outcome != PullRequestCompletionOutcome.Merged)
                return Failed(completion.Reason ?? "The pull request did not merge.");
        }
        var published = false;
        if (project.Review.Publish is { } publish)
        {
            var result = await publisher.PublishAsync(project, publish, cancellationToken);
            if (!result.Success)
                return new(false, result.Message, Merged: true, Published: false);
            published = true;
        }
        var ticket = new TicketId(ticketId);
        var transition = await transitioners.Create(project.Tracker).TransitionAsync(
            ticket, TicketLifecycleStatus.Waiting, TicketLifecycleStatus.Done, cancellationToken);
        if (!transition.IsSuccess)
            logger.LogWarning("Waiting → Done transition {Outcome}: {Error}", transition.Outcome, transition.Error);
        var summary = published
            ? "Approved by a human reviewer. The pull request was merged and the static site was published."
            : "Approved by a human reviewer. The pull request was merged.";
        await lifecycle.FinalizeAsync(tickets, project.Tracker, ticket, project.Tracker.DoneStatus,
            summary, logger, cancellationToken);
        await refresh.RefreshAsync(project, ticketId, null, cancellationToken);
        return new(true, summary, Merged: true, Published: published);
    }

    private static TicketReviewActionView Failed(string message) => new(false, message);
}
