using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Application.Models;

/// <summary>The process result plus the structured last message written by Codex.</summary>
public sealed record FastEditJobOutcome(StepResult Step, string? FinalAnswer);
