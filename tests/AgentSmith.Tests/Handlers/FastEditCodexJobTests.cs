using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Sandbox.Wire;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Handlers;

public sealed class FastEditCodexJobTests
{
    [Fact]
    public async Task RunAsync_LaunchesOneCodexProcessInTheWorkspace_AndReadsItsVerdict()
    {
        var files = new InMemorySandboxFileReader();
        var factory = new Mock<ISandboxFileReaderFactory>();
        factory.Setup(f => f.Create(It.IsAny<ISandbox>())).Returns(files);
        var sandbox = new Mock<ISandbox>();
        var runs = new List<Step>();
        sandbox.Setup(s => s.RunStepAsync(
                It.IsAny<Step>(), It.IsAny<IProgress<StepEvent>?>(), It.IsAny<CancellationToken>()))
            .Returns((Step step, IProgress<StepEvent>? _, CancellationToken _) =>
            {
                runs.Add(step);
                var answerPath = step.Args![5];
                files.Files[answerPath] = Verdict;
                return Task.FromResult(new StepResult(
                    StepResult.CurrentSchemaVersion, step.StepId, 0, false, 1.2, null, string.Empty));
            });
        var sut = new FastEditCodexJob(factory.Object, NullLogger<FastEditCodexJob>.Instance);

        var result = await sut.RunAsync(sandbox.Object, ".agentsmith/runs/r1", "change blue to green", default);

        result.FinalAnswer.Should().Be(Verdict);
        runs.Should().ContainSingle();
        runs[0].WorkingDirectory.Should().Be("/work");
        runs[0].Args.Should().Contain("/shared/codex/bin/codex");
        runs[0].Args![1].Should().Contain("\"$1\" --sandbox workspace-write --ask-for-approval never exec");
        runs[0].Args[1].Should().Contain("--ephemeral");
        files.Files[".agentsmith/runs/r1/fast-edit-prompt.md"].Should().Be("change blue to green");
    }

    [Fact]
    public async Task ExecuteAsync_FailedVerdictWithZeroExitCode_FailsTheCommand()
    {
        var files = new InMemorySandboxFileReader();
        var factory = new Mock<ISandboxFileReaderFactory>();
        factory.Setup(f => f.Create(It.IsAny<ISandbox>())).Returns(files);
        var sandbox = new Mock<ISandbox>();
        sandbox.Setup(s => s.RunStepAsync(
                It.IsAny<Step>(), It.IsAny<IProgress<StepEvent>?>(), It.IsAny<CancellationToken>()))
            .Returns((Step step, IProgress<StepEvent>? _, CancellationToken _) =>
            {
                files.Files[step.Args![5]] = """{"status":"failed","summary":"namespace creation blocked"}""";
                return Task.FromResult(new StepResult(
                    StepResult.CurrentSchemaVersion, step.StepId, 0, false, 1.2, null, string.Empty));
            });
        var documents = new Mock<ITicketDocumentMaterializer>();
        documents.Setup(d => d.MaterializeAsync(sandbox.Object, It.IsAny<string>(),
                It.IsAny<IReadOnlyList<AgentSmith.Contracts.Models.TicketDocumentAttachment>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var handler = new FastEditImplementationHandler(
            new FastEditAttachmentMaterializer(documents.Object, Mock.Of<ISandboxBinaryFileWriter>()),
            new FastEditPrompt(),
            new FastEditCodexJob(factory.Object, NullLogger<FastEditCodexJob>.Instance));
        var pipeline = new PipelineContext();
        pipeline.Set<IReadOnlyList<RepoConnection>>(ContextKeys.Repos, [new RepoConnection { Name = "test-website" }]);
        pipeline.Set<IReadOnlyDictionary<string, ISandbox>>(ContextKeys.Sandboxes,
            new Dictionary<string, ISandbox> { ["default"] = sandbox.Object });
        var context = new FastEditImplementationContext(
            new Ticket(new TicketId("16"), "Edit the header", "Remove calm", null, "Ready", "github"),
            new Repository(new BranchName("agent-taro/16"), "https://example.com/site.git"), pipeline);

        var result = await handler.ExecuteAsync(context, default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("namespace creation blocked");
    }

    private const string Verdict = """
        {"status":"green","build_ran":true,"build_passed":true,"tests_ran":true,"tests_passed":true,"summary":"ok","failing_tests":[],"baseline_failing_tests":[],"ignored_instructions":[]}
        """;
}
