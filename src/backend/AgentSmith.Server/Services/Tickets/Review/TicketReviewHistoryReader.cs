using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Reviews;
using AgentSmith.Contracts.Runs;
using AgentSmith.Infrastructure.Services.Webhooks;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Rework;

namespace AgentSmith.Server.Services.Tickets.Review;

public sealed class TicketReviewHistoryReader(ISourceProviderFactory sources)
{
    public async Task<ReviewHistory> ReadAsync(
        ResolvedProject project, TicketDetailView detail, IReadOnlyList<TicketPullRequestView> open,
        CancellationToken cancellationToken)
    {
        var requests = new List<TicketReviewRequestView>();
        var versions = new List<TicketReviewVersionView>();
        foreach (var pullRequest in open)
        {
            var repo = project.Repos.FirstOrDefault(item =>
                string.Equals(item.Name, pullRequest.Repo, StringComparison.OrdinalIgnoreCase));
            if (repo is null) continue;
            var provider = sources.Create(repo);
            if (provider is IPrReviewThreadReader comments)
            {
                var notes = (await comments.ListAsync(pullRequest.Url, cancellationToken))
                    .SelectMany(thread => thread.Notes).OrderBy(note => note.At).ToList();
                requests.AddRange(Requests(notes, detail.Attempts));
            }
            if (provider is IReviewBranchHistoryProvider branchHistory)
                versions.AddRange((await branchHistory.ListVersionsAsync(pullRequest.Url, cancellationToken))
                    .Select(version => new TicketReviewVersionView(
                        pullRequest.Repo, version.Sha, version.Message, version.At, version.Author, version.Current)));
        }
        var newest = requests.OrderBy(request => request.At).LastOrDefault();
        var state = newest?.State ?? (detail.Attempts.LastOrDefault()?.Status is RunStatuses.Queued or RunStatuses.Running
            ? "building" : "ready");
        return new(state, newest?.Message, requests.OrderBy(request => request.At).ToList(),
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
            result.Add(new(note.HostId, Command(note.Body)!, note.Author?.AuthorLogin, note.At, state, message));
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
        .Replace("Agent Taro — ", string.Empty, StringComparison.Ordinal).Trim();
}
