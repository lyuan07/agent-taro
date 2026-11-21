namespace AgentSmith.Server.Models;

public sealed record TicketChangeReviewView(
    bool Available,
    string? Reason,
    string Branch,
    int Attempt,
    string? RunId,
    string? BeforeHtml,
    string? AfterHtml,
    IReadOnlyList<TicketPullRequestView> PullRequests,
    bool Approvable,
    bool PublishOnApproval,
    string BuildState,
    string? BuildMessage,
    string? InitialRequest,
    IReadOnlyList<TicketReviewRequestView> Requests,
    IReadOnlyList<TicketReviewVersionView> Versions);

public sealed record TicketReviewFeedbackRequest(string Feedback);
public sealed record TicketReviewRestoreRequest(string Repo, string CommitSha);

public sealed record TicketReviewRequestView(
    string Id,
    string Text,
    string? Author,
    DateTimeOffset At,
    string State,
    string? Message);

public sealed record TicketReviewVersionView(
    string Repo,
    string CommitSha,
    string Message,
    DateTimeOffset At,
    string? Author,
    bool Current);

public sealed record TicketReviewActionView(
    bool Success,
    string Message,
    bool Merged = false,
    bool Published = false);
