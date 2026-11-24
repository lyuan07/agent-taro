using System.Text.Json;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Sandbox.Wire;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>Runs exactly one bounded Codex process in the selected sandbox checkout.</summary>
public sealed class FastEditCodexJob(
    ISandboxFileReaderFactory readers,
    ILogger<FastEditCodexJob> logger)
{
    private const string Codex = "/shared/codex/bin/codex";
    private const string Shell = "set -eu; auth=; "
        + "if [ -f /shared/codex-auth/auth.json ]; then auth=/shared/codex-auth/auth.json; "
        + "elif [ -f /run/agentsmith/codex-auth/auth.json ]; then auth=/run/agentsmith/codex-auth/auth.json; fi; "
        + "if [ -n \"$auth\" ]; then mkdir -p \"$HOME/.codex\"; "
        + "cp \"$auth\" \"$HOME/.codex/auth.json\"; chmod 600 \"$HOME/.codex/auth.json\"; fi; "
        + "exec \"$1\" --sandbox workspace-write --ask-for-approval never exec --ephemeral "
        + "--output-schema \"$2\" --output-last-message \"$3\" - < \"$4\"";

    public async Task<FastEditJobOutcome> RunAsync(
        ISandbox sandbox, string runRecordDir, string prompt, CancellationToken ct)
    {
        var files = readers.Create(sandbox);
        var promptPath = $"{runRecordDir}/fast-edit-prompt.md";
        var schemaPath = $"{runRecordDir}/fast-edit-verdict.schema.json";
        var answerPath = $"{runRecordDir}/fast-edit-verdict.json";
        await files.WriteAsync(promptPath, prompt, ct);
        await files.WriteAsync(schemaPath, Schema(), ct);
        var step = new Step(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run,
            Command: "/bin/sh", Args: ["-c", Shell, "fast-edit", Codex, schemaPath, answerPath, promptPath],
            WorkingDirectory: "/work", TimeoutSeconds: 900);
        var progress = new SyncProgress<StepEvent>(e =>
            logger.LogInformation("Fast edit Codex {Kind}: {Line}", e.Kind, e.Line));
        var result = await sandbox.RunStepAsync(step, progress, ct);
        var answer = result.ExitCode == 0 ? await files.TryReadAsync(answerPath, ct) : null;
        return new FastEditJobOutcome(result, answer);
    }

    private static string Schema() => JsonSerializer.Serialize(new
    {
        type = "object",
        additionalProperties = false,
        required = new[] { "status", "build_ran", "build_passed", "tests_ran", "tests_passed", "summary", "failing_tests", "baseline_failing_tests", "ignored_instructions" },
        properties = new
        {
            status = new { type = "string", @enum = new[] { "green", "no-tests", "failed" } },
            build_ran = new { type = "boolean" }, build_passed = new { type = "boolean" },
            tests_ran = new { type = "boolean" }, tests_passed = new { type = "boolean" },
            summary = new { type = "string" },
            failing_tests = new { type = "array", items = new { type = "string" } },
            baseline_failing_tests = new { type = "array", items = new { type = "string" } },
            ignored_instructions = new { type = "array", items = new { type = "object", additionalProperties = false, required = new[] { "quote", "reason" }, properties = new { quote = new { type = "string" }, reason = new { type = "string" } } } }
        }
    });
}
