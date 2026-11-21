using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Tickets.Review;

namespace AgentSmith.Server.Extensions;

internal static class TicketChangeReviewEndpoints
{
    internal static WebApplication MapTicketChangeReviewEndpoints(this WebApplication app)
    {
        app.MapGet("/api/tickets/{project}/{ticketId}/change-review", ReadAsync)
            .Needs(Permissions.RunsRead).InProject(ProjectFrom.Route("project"));
        app.MapPost("/api/tickets/{project}/{ticketId}/change-review/feedback", FeedbackAsync)
            .Needs(Permissions.RunsControl).InProject(ProjectFrom.Route("project"));
        app.MapPost("/api/tickets/{project}/{ticketId}/change-review/restore", RestoreAsync)
            .Needs(Permissions.RunsControl).InProject(ProjectFrom.Route("project"));
        app.MapPost("/api/tickets/{project}/{ticketId}/change-review/approve", ApproveAsync)
            .Needs(Permissions.RunsControl).InProject(ProjectFrom.Route("project"));
        return app;
    }

    private static async Task<IResult> ReadAsync(
        string project, string ticketId, TicketChangeReview review, CancellationToken cancellationToken)
    {
        var view = await review.ReadAsync(TicketQueryEndpoints.Decoded(project),
            TicketQueryEndpoints.Decoded(ticketId), cancellationToken);
        return view is null ? Results.NotFound() : Results.Ok(view);
    }

    private static async Task<IResult> FeedbackAsync(
        string project, string ticketId, TicketReviewFeedbackRequest request,
        TicketChangeReview review, CancellationToken cancellationToken)
    {
        var action = await review.RequestRevisionAsync(TicketQueryEndpoints.Decoded(project),
            TicketQueryEndpoints.Decoded(ticketId), request.Feedback ?? string.Empty, cancellationToken);
        return Result(action);
    }

    private static async Task<IResult> ApproveAsync(
        string project, string ticketId, TicketChangeReview review, CancellationToken cancellationToken)
    {
        var action = await review.ApproveAsync(TicketQueryEndpoints.Decoded(project),
            TicketQueryEndpoints.Decoded(ticketId), cancellationToken);
        return Result(action);
    }

    private static async Task<IResult> RestoreAsync(
        string project, string ticketId, TicketReviewRestoreRequest request,
        TicketChangeReview review, CancellationToken cancellationToken)
    {
        var action = await review.RestoreAsync(TicketQueryEndpoints.Decoded(project),
            TicketQueryEndpoints.Decoded(ticketId), request.Repo ?? string.Empty,
            request.CommitSha ?? string.Empty, cancellationToken);
        return Result(action);
    }

    private static IResult Result(TicketReviewActionView? action) => action switch
    {
        null => Results.NotFound(),
        { Success: true } => Results.Ok(action),
        _ => Results.Conflict(action),
    };
}
