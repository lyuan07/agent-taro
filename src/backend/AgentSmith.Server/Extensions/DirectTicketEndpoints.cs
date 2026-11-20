using System.Security.Claims;
using AgentSmith.Application.Services.Tickets;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Contracts.Tickets;
using AgentSmith.Domain.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.ChatLaunch;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

/// <summary>Files known work and starts its code run without a design-conversation model call.</summary>
internal static class DirectTicketEndpoints
{
    internal static WebApplication MapDirectTicketEndpoints(this WebApplication app)
    {
        app.MapGet("/api/direct-tickets/projects", ProjectsAsync)
            .Needs(Permissions.DialogWrite, Permissions.RunsControl).InProject(ProjectFrom.AcrossProjects);
        app.MapPost("/api/direct-tickets/{project}", CreateAndRunAsync)
            .Needs(Permissions.DialogWrite, Permissions.RunsControl).InProject(ProjectFrom.Route("project"));
        app.MapPost("/api/direct-tickets/{project}/{ticketId}/run", RunExistingAsync)
            .Needs(Permissions.RunsControl).InProject(ProjectFrom.Route("project"));
        return app;
    }
    internal sealed record DirectTicketRequest(string Title, string? Description, string? ExecutionMode, string? AttachmentDialogId);
    internal sealed record DirectTicketRunRequest(string? ExecutionMode);
    internal sealed record DirectTicketProject(string Name, IReadOnlyList<string> Repos);
    internal sealed record DirectTicketResponse(string Project, string TicketId, string Title, string? TicketUrl,
        string? RunId, string State, string? Note, string ExecutionMode);
    private static IResult ProjectsAsync(
        ClaimsPrincipal user, SpecDialogProjectCatalog catalog, CallerProjectScope scopes)
    {
        var dialogs = scopes.For(user, Permissions.DialogWrite);
        var runs = scopes.For(user, Permissions.RunsControl);
        return Results.Ok(catalog.All()
            .Where(project => dialogs.Admits(project.Name) && runs.Admits(project.Name))
            .Select(project => new DirectTicketProject(project.Name, project.Repos))
            .ToList());
    }

    internal static async Task<IResult> CreateAndRunAsync(
        string project, DirectTicketRequest? request, ClaimsPrincipal user,
        IConfigurationLoader configLoader, ServerContext serverContext,
        ITicketProviderFactory ticketFactory, TicketKindResolver kinds,
        ChatTicketRunLauncher launcher, DirectTicketAttachmentBinder attachments,
        CancellationToken cancellationToken)
    {
        var title = request?.Title.Trim() ?? string.Empty;
        var description = request?.Description?.Trim() ?? string.Empty;
        if (title.Length == 0)
            return Results.Text("Give the ticket a title.", "text/plain", statusCode: StatusCodes.Status400BadRequest);

        var decodedProject = TicketQueryEndpoints.Decoded(project);
        var config = configLoader.LoadConfig(serverContext.ConfigPath);
        if (!config.Projects.TryGetValue(decodedProject, out var resolved))
            return Results.Text($"Project '{decodedProject}' is not configured.", "text/plain", statusCode: StatusCodes.Status404NotFound);

        var attachmentDialogId = request?.AttachmentDialogId?.Trim();
        var attachment = await attachments.ResolveAsync(attachmentDialogId, resolved, user, cancellationToken);
        if (attachment.Refusal is not null) return attachment.Refusal;

        var provider = ticketFactory.Create(resolved.Tracker);
        var created = await provider.CreateAsync(
            TicketTitle.Fit(title), description.Length == 0 ? title : description,
            labels: [], kinds.For(resolved, TicketFilingRole.Chat), cancellationToken);

        await attachments.RecordAsync(
            attachment.State, attachmentDialogId, resolved, created.Id.Value, title, description, CancellationToken.None);

        var mode = NormalizeExecutionMode(request?.ExecutionMode);
        if (mode is null)
            return Results.Text("Choose 'fast' or 'big'.", "text/plain", statusCode: StatusCodes.Status400BadRequest);
        var launch = await launcher.LaunchAsync(
            resolved.Name, created.Id.Value, PipelineFor(mode), cancellationToken);
        var state = launch.RunId is null ? "created" : launch.WaitReason is null ? "running" : "queued";
        var note = launch.RunId is null ? launch.Refusal : launch.WaitReason;
        return Results.Ok(new DirectTicketResponse(
            resolved.Name, created.Id.Value, title, created.WebUrl, launch.RunId, state, note, mode));
    }

    internal static async Task<IResult> RunExistingAsync(
        string project, string ticketId, DirectTicketRunRequest? request,
        IConfigurationLoader configLoader, ServerContext serverContext,
        ChatTicketRunLauncher launcher, CancellationToken cancellationToken)
    {
        var decodedProject = TicketQueryEndpoints.Decoded(project);
        var decodedTicketId = TicketQueryEndpoints.Decoded(ticketId).TrimStart('#');
        if (decodedTicketId.Length == 0)
            return Results.Text("Give the ticket an id.", "text/plain", statusCode: StatusCodes.Status400BadRequest);

        var config = configLoader.LoadConfig(serverContext.ConfigPath);
        if (!config.Projects.TryGetValue(decodedProject, out var resolved))
            return Results.Text($"Project '{decodedProject}' is not configured.", "text/plain", statusCode: StatusCodes.Status404NotFound);

        var mode = NormalizeExecutionMode(request?.ExecutionMode);
        if (mode is null)
            return Results.Text("Choose 'fast' or 'big'.", "text/plain", statusCode: StatusCodes.Status400BadRequest);
        var launch = await launcher.LaunchAsync(
            resolved.Name, decodedTicketId, PipelineFor(mode), cancellationToken);
        var state = launch.RunId is null ? "created" : launch.WaitReason is null ? "running" : "queued";
        var note = launch.RunId is null ? launch.Refusal : launch.WaitReason;
        return Results.Ok(new DirectTicketResponse(
            resolved.Name, decodedTicketId, string.Empty, null, launch.RunId, state, note, mode));
    }

    internal static string PipelineFor(string executionMode) =>
        executionMode == "fast" ? PipelinePresets.FastEditName : PipelinePresets.CodeName;

    private static string? NormalizeExecutionMode(string? executionMode) =>
        executionMode?.Trim().ToLowerInvariant() switch
        {
            null or "" => "big",
            "fast" => "fast",
            "big" => "big",
            _ => null,
        };
}
