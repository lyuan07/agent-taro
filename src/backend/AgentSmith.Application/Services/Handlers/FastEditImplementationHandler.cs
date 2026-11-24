using System.Diagnostics;
using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>Hands a single-repository Fast edit to one Codex process and records its verdict.</summary>
public sealed class FastEditImplementationHandler(
    FastEditAttachmentMaterializer attachments,
    FastEditPrompt prompts,
    FastEditCodexJob job) : ICommandHandler<FastEditImplementationContext>
{
    public async Task<CommandResult> ExecuteAsync(
        FastEditImplementationContext context, CancellationToken cancellationToken)
    {
        var failure = ResolveWorkspace(context.Pipeline, out var sandbox);
        if (failure is not null) return CommandResult.Fail(failure);
        var runDir = RunDirectory(context.Pipeline);
        var materialized = await attachments.MaterializeAsync(
            sandbox, context.Pipeline, runDir, cancellationToken);
        var stopwatch = Stopwatch.StartNew();
        var outcome = await job.RunAsync(
            sandbox, runDir, prompts.Build(context, materialized), cancellationToken);
        stopwatch.Stop();
        return Record(context.Pipeline, outcome, stopwatch.Elapsed);
    }

    private static CommandResult Record(
        PipelineContext pipeline, FastEditJobOutcome outcome, TimeSpan elapsed)
    {
        if (outcome.Step.TimedOut || outcome.Step.ExitCode != 0)
            return CommandResult.Fail(
                $"Codex implementation job failed (exit {outcome.Step.ExitCode}): {outcome.Step.ErrorMessage ?? "no diagnostic"}");
        var verification = MasterVerificationParser.TryParse(outcome.FinalAnswer);
        if (verification is null)
            return CommandResult.Fail("Codex implementation job returned no structured verification verdict.");
        pipeline.Set(ContextKeys.MasterAnswer, outcome.FinalAnswer!);
        pipeline.Set(ContextKeys.MasterSkillName, "fast-edit-codex-job");
        pipeline.Set(ContextKeys.MasterTurnsUsed, 1);
        pipeline.Set(ContextKeys.MasterVerification, verification);
        if (verification.Status is not (VerificationStatus.Green or VerificationStatus.NoTests))
            return CommandResult.Fail($"Codex implementation verification failed: {verification.Summary ?? "no diagnostic"}");

        pipeline.Set(ContextKeys.CodeChanges, (IReadOnlyList<CodeChange>)[]);
        return CommandResult.Ok(
            $"Codex implementation job produced a reviewable workspace in {elapsed.TotalSeconds:F1}s ({verification.Status}).");
    }

    private static string? ResolveWorkspace(PipelineContext pipeline, out ISandbox sandbox)
    {
        sandbox = null!;
        var repos = pipeline.Get<IReadOnlyList<RepoConnection>>(ContextKeys.Repos);
        if (repos.Count != 1)
            return "Fast edit requires exactly one repository; use Big edit for cross-repository work.";
        if (!pipeline.TryGet<IReadOnlyDictionary<string, ISandbox>>(ContextKeys.Sandboxes, out var sandboxes)
            || sandboxes is null || sandboxes.Count == 0)
            return "Fast edit could not resolve the isolated repository workspace.";
        sandbox = sandboxes.First().Value;
        return null;
    }

    private static string RunDirectory(PipelineContext pipeline) =>
        pipeline.TryGet<string>(ContextKeys.RunId, out var runId) && !string.IsNullOrWhiteSpace(runId)
            ? RunRecordPaths.RelativeDir(runId!)
            : RunRecordPaths.AgentSmithDir;
}
