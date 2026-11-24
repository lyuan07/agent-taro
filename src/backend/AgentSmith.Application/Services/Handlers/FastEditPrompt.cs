using System.Text;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Prompts;
using AgentSmith.Application.Services.Specs;
using AgentSmith.Domain.Entities;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>The complete, non-conversational requirement record for the implementation job.</summary>
public sealed class FastEditPrompt
{
    public string Build(FastEditImplementationContext context, FastEditAttachments attachments)
    {
        var conversation = TicketConversationPromptSection.Render(context.Pipeline);
        return $"""
            You are the only implementation job for this Fast edit. Work directly in the current isolated
            repository checkout. Read the repository's instructions and relevant source before editing.
            Make the smallest complete change and leave the reviewable changes uncommitted.
            Do not create a branch, commit, pull request, or deployment;
            the surrounding workflow owns those actions. Do not start a planning or progress conversation.

            Fast edit verification:
            - Run only the narrowest meaningful checks for the changed behavior. Select explicit test
              files, cases, or filters. For a dashboard change, use
              `pnpm --dir src/dashboard exec vitest run <relevant-test-files>`.
            - Do not run an unfiltered suite, a repository-wide build or type check, or a baseline suite.
              Repository-wide checks belong in CI or Big edit.
            - Skip production builds for small edits. If the change itself affects building or packaging,
              run the smallest applicable build once. Do not retry the build, fetch missing infrastructure,
              or create mocks or workarounds solely to get a build to run.
            - Rerun a failing focused test only after changing code to address that failure. If a required
              focused check is blocked by the environment, stop verification and report the blocker.
            - Run `git diff --check` and include the focused checks you actually ran in the verdict summary.

            {TicketBlock(context.Ticket)}

            {conversation}

            {AttachmentSection(attachments)}

            Finish with one JSON object matching the supplied output schema. Report measured build/test
            outcomes honestly. Use status "green" when verification passes, "no-tests" only when the
            repository genuinely has no applicable tests, and "failed" for any regression or incomplete work.
            """;
    }

    private static string TicketBlock(Ticket ticket)
    {
        var criteria = TicketHtmlConverter.ToText(ticket.AcceptanceCriteria);
        return TicketPromptDelimiters.Wrap($"""
            **ID:** {ticket.Id}
            **Title:** {ticket.Title}
            **Description:** {TicketHtmlConverter.ToText(ticket.Description)}
            **Acceptance Criteria:** {(criteria.Length > 0 ? criteria : "None specified")}
            """);
    }

    private static string AttachmentSection(FastEditAttachments attachments)
    {
        if (attachments.Documents.Count == 0 && attachments.Images.Count == 0 && attachments.OtherBinaries.Count == 0)
            return string.Empty;
        var lines = new StringBuilder();
        foreach (var document in attachments.Documents)
            lines.AppendLine($"- document: {document.Path} (from '{document.OriginFileName}')");
        foreach (var image in attachments.Images)
            lines.AppendLine($"- image: {image} (inspect it when relevant)");
        foreach (var binary in attachments.OtherBinaries)
            lines.AppendLine($"- unavailable binary: {binary.FileName}");
        return TicketPromptDelimiters.WrapSection("## Ticket attachments", lines.ToString().TrimEnd());
    }
}
