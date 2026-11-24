using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using FluentAssertions;

namespace AgentSmith.Tests.Handlers;

public sealed class FastEditPromptTests
{
    [Fact]
    public void Build_CarriesTicketRevisionConversationAndMaterializedAttachments()
    {
        var pipeline = new PipelineContext();
        pipeline.Set<IReadOnlyList<TicketComment>>(ContextKeys.TicketComments,
        [
            new("operator", DateTimeOffset.Parse("2026-11-23T10:00:00Z"), "Revision: use green, not pink.")
        ]);
        var ticket = new Ticket(new TicketId("42"), "Change the color", "Make it green", null,
            "Ready", "github");
        var context = new FastEditImplementationContext(
            ticket, new Repository(new BranchName("review/42"), "https://example/repo.git"), pipeline);
        var attachments = new FastEditAttachments(
            [new MaterializedTicketDocument(".agentsmith/runs/r1/attachments/brief.md", "brief.md")],
            [".agentsmith/runs/r1/attachments/01-reference.png"], []);

        var prompt = new FastEditPrompt().Build(context, attachments);

        prompt.Should().Contain("Revision: use green, not pink.")
            .And.Contain("attachments/brief.md")
            .And.Contain("attachments/01-reference.png")
            .And.Contain("vitest run <relevant-test-files>")
            .And.Contain("Do not run an unfiltered suite")
            .And.Contain("Skip production builds for small edits")
            .And.Contain("Do not retry the build")
            .And.Contain("Rerun a failing focused test only after changing code")
            .And.Contain("Do not create a branch, commit, pull request, or deployment");
    }
}
