namespace AgentSmith.Contracts.Commands;

public static partial class PipelinePresets
{
    /// <summary>
    /// Agent Taro's low-ceremony implementation path. It keeps the normal isolated checkout,
    /// project instructions, test-running coding master, result record and draft PR, but skips
    /// repository-scoping analysis and the derive/review/revise specification sequence.
    /// </summary>
    public const string FastEditName = "fast-edit";

    /// <summary>
    /// Fast edit deliberately reuses the proven coding catalog contract. This keeps the
    /// operator-pinned skills catalog unchanged while the run itself remains identifiable
    /// as <c>fast-edit</c> for status, cost, retry and telemetry.
    /// </summary>
    public static string CatalogPipelineName(string pipelineName) =>
        string.Equals(pipelineName, FastEditName, StringComparison.OrdinalIgnoreCase)
            ? CodeName
            : pipelineName;

    public static readonly IReadOnlyList<string> FastEdit =
    [
        CommandNames.LoadCatalog,
        CommandNames.PipelineNameInitializer,
        CommandNames.FetchTicket,
        CommandNames.CheckoutSource,
        CommandNames.RunPreflight,
        CommandNames.SetupRegistryAuth,
        CommandNames.BootstrapCheck, CommandNames.BootstrapGate,
        CommandNames.LoadCodingPrinciples, CommandNames.LoadMemoryIndex,
        CommandNames.LoadDesignSystem,
        CommandNames.LoadContext,
        CommandNames.MaterializeReferenceSets,
        CommandNames.AgenticMaster,
        CommandNames.MasterOpenQuestions,
        CommandNames.WriteRunResult,
        CommandNames.CommitAndPR,
        CommandNames.PrCrossLink,
    ];
}
