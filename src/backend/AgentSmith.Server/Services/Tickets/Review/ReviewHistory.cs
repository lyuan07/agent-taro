using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Tickets.Review;

public sealed record ReviewHistory(
    string BuildState,
    string? BuildMessage,
    IReadOnlyList<TicketReviewRequestView> Requests,
    IReadOnlyList<TicketReviewVersionView> Versions);
