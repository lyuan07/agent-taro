using AgentSmith.Contracts.Commands;
using AgentSmith.Server.Extensions;
using FluentAssertions;

namespace AgentSmith.Tests.Server;

public sealed class DirectTicketExecutionModeTests
{
    [Theory]
    [InlineData("fast", PipelinePresets.FastEditName)]
    [InlineData("big", PipelinePresets.CodeName)]
    public void PipelineFor_UsesTheOperatorSelectedExecutionMode(string mode, string expected)
    {
        DirectTicketEndpoints.PipelineFor(mode).Should().Be(expected);
    }
}
