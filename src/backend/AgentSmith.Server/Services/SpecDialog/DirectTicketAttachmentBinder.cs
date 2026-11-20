using System.Security.Claims;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// Binds uploads from the direct-ticket composer to the ticket-text approval record that a run
/// already knows how to carry into its isolated workspace.
/// </summary>
public sealed class DirectTicketAttachmentBinder(
    SpecDialogConversationResolver conversations,
    SpecDialogSessionManager sessions,
    GraphTicketApproval approvals)
{
    public async Task<(ConversationState? State, IResult? Refusal)> ResolveAsync(
        string? dialogId, ResolvedProject project, ClaimsPrincipal user, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(dialogId)) return (null, null);
        var target = await conversations.ResolveOrOpenAsync(dialogId, project.Name, user, ct);
        if (target.BelongsToAnother)
            return (null, Results.Text("Those attachments belong to another conversation.", "text/plain",
                statusCode: StatusCodes.Status409Conflict));
        var state = await sessions.GetOpenByThreadAsync(DispatcherDefaults.PlatformDashboard, dialogId, ct);
        if (state is null || !string.Equals(state.Scope?.Project, project.Name, StringComparison.Ordinal))
            return (null, Results.Text("Those attachments are not available in this project.", "text/plain",
                statusCode: StatusCodes.Status400BadRequest));
        return (state, null);
    }

    public async Task RecordAsync(
        ConversationState? state, string? dialogId, ResolvedProject project, string ticketId,
        string title, string description, CancellationToken ct)
    {
        if (state is null || string.IsNullOrEmpty(dialogId)) return;
        var ticket = new GraphTicket(
            "direct", title, description.Length == 0 ? title : description,
            Done: [], Requires: [], Repos: [.. project.Repos.Select(repo => repo.Name)]);
        await approvals.RecordAsync(state, project, ticketId, ticket, ct);
        await sessions.CloseAsync(DispatcherDefaults.PlatformDashboard, dialogId, ct);
    }
}
