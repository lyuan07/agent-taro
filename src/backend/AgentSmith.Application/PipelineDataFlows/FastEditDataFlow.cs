using AgentSmith.Contracts.Pipeline;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>The fast-edit master reads and writes through the same permissive sandbox contract as code.</summary>
public sealed class FastEditDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => Contracts.Commands.PipelinePresets.FastEditName;

    public override IReadOnlyList<StepDataFlowEdge> Edges { get; } = [Wildcard];
}
