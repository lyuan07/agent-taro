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

public sealed class TicketChangeReview(
    AgentSmithConfig config,
    TicketDetailReader details,
    ISourceProviderFactory sources,
    ITicketProviderFactory tickets,
    ITicketStatusTransitionerFactory transitioners,
    TicketLifecycle lifecycle,
    IReworkNudges nudges,
    PrReviewRecordRefresh refresh,
    ILogger<TicketChangeReview> logger)
{
    public async Task<TicketChangeReviewView?> ReadAsync(
        string projectName, string ticketId, CancellationToken cancellationToken)
    {
        if (!TryProject(projectName, out var project)) return null;
        var detail = await details.ReadAsync(projectName, ticketId, cancellationToken);
        if (detail is null) return null;
        var open = OpenPullRequests(detail);
        var latest = detail.Attempts.LastOrDefault();
        var preview = project.Review.Preview;
        if (!project.Review.ManualApproval)
            return View(detail, latest, [], false, "Manual approval is not enabled for this project.", null, null, project);
        if (open.Count == 0)
            return View(detail, latest, open, false, "There is no open pull request to review.", null, null, project);
        if (preview is null)
            return View(detail, latest, open, false, "This project has no browser preview configuration.", null, null, project);
        var repo = FindRepo(project, preview.Repo);
        if (repo is null)
            return View(detail, latest, open, false, $"Preview repository '{preview.Repo}' is not configured.", null, null, project);

        var provider = sources.Create(repo);
        var branch = new BranchName(detail.Branch);
        var beforeHtml = await provider.TryReadFileAsync(preview.HtmlPath, cancellationToken);
        var beforeCss = await provider.TryReadFileAsync(preview.CssPath, cancellationToken);
        var afterHtml = await provider.TryReadFileAsync(preview.HtmlPath, branch, cancellationToken);
        var afterCss = await provider.TryReadFileAsync(preview.CssPath, branch, cancellationToken);
        if (beforeHtml is null || beforeCss is null || afterHtml is null || afterCss is null)
            return View(detail, latest, open, false, "The configured preview files could not be read from both branches.", null, null, project);

        return View(detail, latest, open, true, null,
            StaticReviewDocument.Compose(beforeHtml, beforeCss, preview.CssPath),
            StaticReviewDocument.Compose(afterHtml, afterCss, preview.CssPath), project);
    }

    public async Task<TicketReviewActionView?> RequestRevisionAsync(
        string projectName, string ticketId, string feedback, CancellationToken cancellationToken)
    {
        if (!TryProject(projectName, out var project)) return null;
        if (!project.Review.ManualApproval)
            return Failed("Manual approval is not enabled for this project.");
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
            await comments.PostCommentAsync(pullRequest.Number,
                "/agent-taro\n\n" + trimmed, cancellationToken);
            await nudges.EnqueueAsync(new ReworkNudgeRequest(
                projectName, ticketId, ReworkNudgeOrigin.PullRequest, pullRequest.Url), cancellationToken);
        }

        return new(true, "Revision requested. Agent Taro will create a new attempt and update the proposed preview.");
    }

    public async Task<TicketReviewActionView?> ApproveAsync(
        string projectName, string ticketId, CancellationToken cancellationToken)
    {
        if (!TryProject(projectName, out var project)) return null;
        if (!project.Review.ManualApproval)
            return Failed("Manual approval is not enabled for this project.");
        var detail = await details.ReadAsync(projectName, ticketId, cancellationToken);
        if (detail is null) return null;
        var latest = detail.Attempts.LastOrDefault();
        if (latest is null || latest.Status != RunStatuses.Success)
            return Failed("Only the newest successful attempt can be approved.");
        var open = OpenPullRequests(detail);
        if (open.Count == 0) return Failed("There is no open pull request to approve.");

        foreach (var pullRequest in open)
        {
            var repo = FindRepo(project, pullRequest.Repo);
            if (repo is null) return Failed($"Repository '{pullRequest.Repo}' is not configured.");
            var completion = await sources.Create(repo).CompletePullRequestAsync(
                pullRequest.Url, new BranchName(detail.Branch), cancellationToken);
            if (completion.Outcome != PullRequestCompletionOutcome.Merged)
                return Failed(completion.Reason ?? "The pull request did not merge.", merged: false);
        }

        var published = false;
        if (project.Review.Publish is { } publish)
        {
            var result = await PublishAsync(project, publish, cancellationToken);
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

    private async Task<TicketReviewActionView> PublishAsync(
        ResolvedProject project, StaticSitePublishConfig publish, CancellationToken cancellationToken)
    {
        var repo = FindRepo(project, publish.Repo);
        if (repo is null) return Failed($"Publish repository '{publish.Repo}' is not configured.");
        if (publish.Files.Count == 0) return Failed("No publish files are configured.");
        var provider = sources.Create(repo);
        var files = new List<RepoFile>();
        foreach (var file in publish.Files)
        {
            if (!SafeRelativePath(file)) return Failed($"Publish path '{file}' is not safe.");
            var sourcePath = string.IsNullOrWhiteSpace(publish.SourceDirectory)
                ? file : publish.SourceDirectory.TrimEnd('/') + "/" + file;
            var content = await provider.TryReadFileAsync(sourcePath, cancellationToken);
            if (content is null) return Failed($"Publish source '{sourcePath}' was not found after merge.");
            files.Add(new RepoFile(file, content));
        }
        var write = await provider.WriteFilesToBranchAsync(new BranchName(publish.Branch), files,
            "Publish approved Agent Taro change", cancellationToken);
        return write.Written
            ? new(true, "The approved site was published.", Merged: true, Published: true)
            : Failed(write.Error ?? "The publish branch could not be updated.", merged: true);
    }

    private bool TryProject(string name, out ResolvedProject project) =>
        config.Projects.TryGetValue(name, out project!);

    private static RepoConnection? FindRepo(ResolvedProject project, string name) =>
        project.Repos.FirstOrDefault(repo => string.Equals(repo.Name, name, StringComparison.OrdinalIgnoreCase));

    private static IReadOnlyList<TicketPullRequestView> OpenPullRequests(TicketDetailView detail) =>
        [.. detail.Summary.PullRequests.Where(pr => pr.State == PrReviewStates.Open)];

    private static TicketChangeReviewView View(
        TicketDetailView detail, TicketAttemptView? latest, IReadOnlyList<TicketPullRequestView> open,
        bool available, string? reason, string? before, string? after, ResolvedProject project) =>
        new(available, reason, detail.Branch, latest?.Number ?? 0, latest?.RunId, before, after, open,
            project.Review.ManualApproval && latest?.Status == RunStatuses.Success && open.Count > 0,
            project.Review.Publish is not null);

    private static bool SafeRelativePath(string path) =>
        !string.IsNullOrWhiteSpace(path)
        && !Path.IsPathRooted(path)
        && !path.Split('/', StringSplitOptions.RemoveEmptyEntries).Contains("..", StringComparer.Ordinal);

    private static TicketReviewActionView Failed(string message, bool merged = false) =>
        new(false, message, Merged: merged);
}
