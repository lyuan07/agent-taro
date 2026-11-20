using System.Security.Claims;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

internal static class SpecDialogCancelEndpoints
{
    internal static WebApplication MapSpecDialogCancelEndpoints(this WebApplication app)
    {
        app.MapPost("/api/spec-dialog/{dialogId}/cancel", CancelAsync)
            .Needs(Permissions.DialogWrite).InProject(ProjectFrom.Dialog);
        return app;
    }

    internal static async Task<IResult> CancelAsync(
        string dialogId, ClaimsPrincipal user, SpecDialogOwnership ownership,
        SpecDialogSessionManager sessions, SpecDialogTurnCancellation cancellation,
        CancellationToken cancellationToken)
    {
        var owner = ownership.OwnerOf(user);
        if (!await ownership.MayWatchAsync(dialogId, owner, cancellationToken))
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        var state = await sessions.GetOpenByThreadAsync(
            DispatcherDefaults.PlatformDashboard, dialogId, cancellationToken);
        if (state is null) return Results.NotFound("No conversation is open here.");
        return cancellation.Cancel(state.JobId)
            ? Results.Accepted()
            : Results.Conflict("This conversation is not working right now.");
    }
}
