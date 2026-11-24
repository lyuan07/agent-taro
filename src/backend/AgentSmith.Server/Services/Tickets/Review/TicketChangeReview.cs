using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Reviews;
using AgentSmith.Contracts.Runs;
using AgentSmith.Domain.Models;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Tickets.Review;

public sealed class TicketChangeReview(
    AgentSmithConfig config,
    TicketDetailReader details,
    ISourceProviderFactory sources,
    TicketReviewHistoryReader history,
    TicketReviewRevisionActions revisions,
    TicketReviewApproval approval)
{
    public async Task<TicketChangeReviewView?> ReadAsync(
        string projectName, string ticketId, CancellationToken cancellationToken)
    {
        if (!config.Projects.TryGetValue(projectName, out var project)) return null;
        var detail = await details.ReadAsync(projectName, ticketId, cancellationToken);
        if (detail is null) return null;
        var open = OpenPullRequests(detail);
        var latest = detail.Attempts.LastOrDefault();
        var reviewHistory = await history.ReadAsync(project, detail, open, cancellationToken);
        var preview = project.Review.Preview;
        if (!project.Review.ManualApproval)
            return View(detail, latest, [], false, "Manual approval is not enabled for this project.", null, null, project, reviewHistory);
        if (open.Count == 0)
            return View(detail, latest, open, false, "There is no open pull request to review.", null, null, project, reviewHistory);
        if (preview is null)
            return View(detail, latest, open, false, "This project has no browser preview configuration.", null, null, project, reviewHistory);
        var repo = FindRepo(project, preview.Repo);
        if (repo is null)
            return View(detail, latest, open, false, $"Preview repository '{preview.Repo}' is not configured.", null, null, project, reviewHistory);
        var provider = sources.Create(repo);
        var branch = new BranchName(detail.Branch);
        var beforeHtml = await provider.TryReadFileAsync(preview.HtmlPath, cancellationToken);
        var beforeCss = await provider.TryReadFileAsync(preview.CssPath, cancellationToken);
        var afterHtml = await provider.TryReadFileAsync(preview.HtmlPath, branch, cancellationToken);
        var afterCss = await provider.TryReadFileAsync(preview.CssPath, branch, cancellationToken);
        if (beforeHtml is null || beforeCss is null || afterHtml is null || afterCss is null)
            return View(detail, latest, open, false, "The configured preview files could not be read from both branches.", null, null, project, reviewHistory);
        return View(detail, latest, open, true, null,
            StaticReviewDocument.Compose(beforeHtml, beforeCss, preview.CssPath),
            StaticReviewDocument.Compose(afterHtml, afterCss, preview.CssPath), project, reviewHistory);
    }

    public Task<TicketReviewActionView?> RequestRevisionAsync(
        string projectName, string ticketId, string feedback, CancellationToken cancellationToken) =>
        revisions.RequestAsync(projectName, ticketId, feedback, cancellationToken);

    public Task<TicketReviewActionView?> RestoreAsync(
        string projectName, string ticketId, string repoName, string commitSha, CancellationToken cancellationToken) =>
        revisions.RestoreAsync(projectName, ticketId, repoName, commitSha, cancellationToken);

    public Task<TicketReviewActionView?> ApproveAsync(
        string projectName, string ticketId, CancellationToken cancellationToken) =>
        approval.ApproveAsync(projectName, ticketId, cancellationToken);

    private static RepoConnection? FindRepo(ResolvedProject project, string name) =>
        project.Repos.FirstOrDefault(repo => string.Equals(repo.Name, name, StringComparison.OrdinalIgnoreCase));

    private static IReadOnlyList<TicketPullRequestView> OpenPullRequests(TicketDetailView detail) =>
        [.. detail.Summary.PullRequests.Where(pr => pr.State == PrReviewStates.Open)];

    private static TicketChangeReviewView View(
        TicketDetailView detail, TicketAttemptView? latest, IReadOnlyList<TicketPullRequestView> open,
        bool available, string? reason, string? before, string? after, ResolvedProject project,
        ReviewHistory history) =>
        new(available, reason, detail.Branch, latest?.Number ?? 0, latest?.RunId, before, after, open,
            project.Review.ManualApproval && latest?.Status == RunStatuses.Success && open.Count > 0
                && history.BuildState == "ready",
            project.Review.Publish is not null, history.BuildState, history.BuildMessage,
            detail.Summary.Title, history.Requests, history.Versions);
}
