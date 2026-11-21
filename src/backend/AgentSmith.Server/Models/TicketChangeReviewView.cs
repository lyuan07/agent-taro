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
    bool PublishOnApproval);

public sealed record TicketReviewFeedbackRequest(string Feedback);

public sealed record TicketReviewActionView(
    bool Success,
    string Message,
    bool Merged = false,
    bool Published = false);
