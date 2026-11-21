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
        var history = await ReadHistoryAsync(project, detail, open, cancellationToken);
        var preview = project.Review.Preview;
        if (!project.Review.ManualApproval)
            return View(detail, latest, [], false, "Manual approval is not enabled for this project.", null, null, project, history);
        if (open.Count == 0)
            return View(detail, latest, open, false, "There is no open pull request to review.", null, null, project, history);
        if (preview is null)
            return View(detail, latest, open, false, "This project has no browser preview configuration.", null, null, project, history);
        var repo = FindRepo(project, preview.Repo);
        if (repo is null)
            return View(detail, latest, open, false, $"Preview repository '{preview.Repo}' is not configured.", null, null, project, history);

        var provider = sources.Create(repo);
        var branch = new BranchName(detail.Branch);
        var beforeHtml = await provider.TryReadFileAsync(preview.HtmlPath, cancellationToken);
        var beforeCss = await provider.TryReadFileAsync(preview.CssPath, cancellationToken);
        var afterHtml = await provider.TryReadFileAsync(preview.HtmlPath, branch, cancellationToken);
        var afterCss = await provider.TryReadFileAsync(preview.CssPath, branch, cancellationToken);
        if (beforeHtml is null || beforeCss is null || afterHtml is null || afterCss is null)
            return View(detail, latest, open, false, "The configured preview files could not be read from both branches.", null, null, project, history);

        return View(detail, latest, open, true, null,
            StaticReviewDocument.Compose(beforeHtml, beforeCss, preview.CssPath),
            StaticReviewDocument.Compose(afterHtml, afterCss, preview.CssPath), project, history);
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

        return new(true, "Revision queued.");
    }

    public async Task<TicketReviewActionView?> RestoreAsync(
        string projectName, string ticketId, string repoName, string commitSha,
        CancellationToken cancellationToken)
    {
        if (!TryProject(projectName, out var project)) return null;
        if (!project.Review.ManualApproval)
            return Failed("Manual approval is not enabled for this project.");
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
        bool available, string? reason, string? before, string? after, ResolvedProject project,
        ReviewHistory history) =>
        new(available, reason, detail.Branch, latest?.Number ?? 0, latest?.RunId, before, after, open,
            project.Review.ManualApproval && latest?.Status == RunStatuses.Success && open.Count > 0
                && history.BuildState == "ready",
            project.Review.Publish is not null, history.BuildState, history.BuildMessage,
            detail.Summary.Title, history.Requests, history.Versions);

    private async Task<ReviewHistory> ReadHistoryAsync(
        ResolvedProject project, TicketDetailView detail, IReadOnlyList<TicketPullRequestView> open,
        CancellationToken cancellationToken)
    {
        var requests = new List<TicketReviewRequestView>();
        var versions = new List<TicketReviewVersionView>();
        foreach (var pullRequest in open)
        {
            var repo = FindRepo(project, pullRequest.Repo);
            if (repo is null) continue;
            var provider = sources.Create(repo);
            if (provider is IPrReviewThreadReader comments)
            {
                var notes = (await comments.ListAsync(pullRequest.Url, cancellationToken))
                    .SelectMany(thread => thread.Notes).OrderBy(note => note.At).ToList();
                requests.AddRange(Requests(notes, detail.Attempts));
            }
            if (provider is IReviewBranchHistoryProvider branchHistory)
            {
                versions.AddRange((await branchHistory.ListVersionsAsync(pullRequest.Url, cancellationToken))
                    .Select(version => new TicketReviewVersionView(
                        pullRequest.Repo, version.Sha, version.Message, version.At, version.Author, version.Current)));
            }
        }

        var newest = requests.OrderBy(request => request.At).LastOrDefault();
        var state = newest?.State ?? (detail.Attempts.LastOrDefault()?.Status is RunStatuses.Queued or RunStatuses.Running
            ? "building" : "ready");
        return new ReviewHistory(state, newest?.Message, requests.OrderBy(request => request.At).ToList(),
            versions.OrderBy(version => version.At).ToList());
    }

    private static IReadOnlyList<TicketReviewRequestView> Requests(
        IReadOnlyList<PrReviewNote> notes, IReadOnlyList<TicketAttemptView> attempts)
    {
        var people = notes.Where(note => !note.IsOurs && Command(note.Body) is not null).ToList();
        var ours = notes.Where(note => note.IsOurs).ToList();
        var result = new List<TicketReviewRequestView>();
        for (var index = 0; index < people.Count; index++)
        {
            var note = people[index];
            var nextAt = index + 1 < people.Count ? people[index + 1].At : DateTimeOffset.MaxValue;
            var response = ours.FirstOrDefault(item => item.At >= note.At && item.At < nextAt);
            var attempt = attempts.FirstOrDefault(item => item.Cause?.At >= note.At.AddSeconds(-2)
                && item.Cause.At < nextAt);
            var (state, message) = RequestState(response, attempt);
            result.Add(new TicketReviewRequestView(note.HostId, Command(note.Body)!, note.Author?.AuthorLogin,
                note.At, state, message));
        }
        return result;
    }

    private static (string State, string? Message) RequestState(PrReviewNote? response, TicketAttemptView? attempt)
    {
        if (response?.Body.Contains("did not start a rework", StringComparison.OrdinalIgnoreCase) == true)
            return ("failed", CleanResponse(response.Body));
        return attempt?.Status switch
        {
            RunStatuses.Queued or RunStatuses.Running or RunStatuses.WaitingForInput => ("building", null),
            RunStatuses.Success or RunStatuses.Shortfall => ("ready", null),
            RunStatuses.Failed => ("failed", attempt.Summary ?? "The change could not be built."),
            _ when response?.Body.Contains("started as run", StringComparison.OrdinalIgnoreCase) == true => ("building", null),
            _ => ("queued", null),
        };
    }

    private static string? Command(string body)
    {
        if (!body.TrimStart().StartsWith("/agent-taro", StringComparison.OrdinalIgnoreCase)) return null;
        var split = body.Split('\n', 2);
        return split.Length == 2 ? split[1].Trim() : string.Empty;
    }

    private static string CleanResponse(string body) => body
        .Replace(ReworkTexts.PrMarker, string.Empty, StringComparison.Ordinal)
        .Replace("Agent Taro — ", string.Empty, StringComparison.Ordinal)
        .Trim();

    private sealed record ReviewHistory(
        string BuildState,
        string? BuildMessage,
        IReadOnlyList<TicketReviewRequestView> Requests,
        IReadOnlyList<TicketReviewVersionView> Versions)
    {
        public static ReviewHistory Empty { get; } = new("ready", null, [], []);
    }

    private static bool SafeRelativePath(string path) =>
        !string.IsNullOrWhiteSpace(path)
        && !Path.IsPathRooted(path)
        && !path.Split('/', StringSplitOptions.RemoveEmptyEntries).Contains("..", StringComparer.Ordinal);

    private static TicketReviewActionView Failed(string message, bool merged = false) =>
        new(false, message, Merged: merged);
}
