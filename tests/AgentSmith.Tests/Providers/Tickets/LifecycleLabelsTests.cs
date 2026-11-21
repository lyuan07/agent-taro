using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Tickets;
using FluentAssertions;

namespace AgentSmith.Tests.Providers.Tickets;

public sealed class LifecycleLabelsTests
{
    [Theory]
    [InlineData(TicketLifecycleStatus.Pending, "agent-taro:pending")]
    [InlineData(TicketLifecycleStatus.Enqueued, "agent-taro:enqueued")]
    [InlineData(TicketLifecycleStatus.InProgress, "agent-taro:in-progress")]
    [InlineData(TicketLifecycleStatus.Done, "agent-taro:done")]
    [InlineData(TicketLifecycleStatus.Failed, "agent-taro:failed")]
    [InlineData(TicketLifecycleStatus.Waiting, "agent-taro:waiting")]
    [InlineData(TicketLifecycleStatus.Shortfall, "agent-taro:shortfall")]
    public void For_AllStatuses_ReturnsExpectedLabel(TicketLifecycleStatus status, string expected)
    {
        LifecycleLabels.For(status).Should().Be(expected);
        LifecycleLabels.LegacyFor(status).Should().Be(expected.Replace("agent-taro:", "agent-smith:"));
    }

    [Theory]
    [InlineData("in-progress", TicketLifecycleStatus.InProgress)]
    [InlineData("In Progress", TicketLifecycleStatus.InProgress)]
    [InlineData("in_progress", TicketLifecycleStatus.InProgress)]
    [InlineData("DONE", TicketLifecycleStatus.Done)]
    [InlineData(" pending ", TicketLifecycleStatus.Pending)]
    public void TryParseName_KnownBareName_ParsesCaseAndSeparatorInsensitive(
        string bareName, TicketLifecycleStatus expected)
    {
        LifecycleLabels.TryParseName(bareName, out var status).Should().BeTrue();
        status.Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("bogus")]
    [InlineData(null)]
    public void TryParseName_UnknownOrEmpty_ReturnsFalse(string? bareName)
    {
        LifecycleLabels.TryParseName(bareName, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("agent-taro:pending", TicketLifecycleStatus.Pending, true)]
    [InlineData("agent-taro:in-progress", TicketLifecycleStatus.InProgress, true)]
    [InlineData("agent-taro:done", TicketLifecycleStatus.Done, true)]
    [InlineData("agent-taro:waiting", TicketLifecycleStatus.Waiting, true)]
    [InlineData("agent-smith:failed", TicketLifecycleStatus.Failed, true)]
    [InlineData("agent-taro:bogus", default(TicketLifecycleStatus), false)]
    [InlineData("bug", default(TicketLifecycleStatus), false)]
    public void TryParse_ValidAndInvalid_BehavesAsExpected(
        string label, TicketLifecycleStatus expected, bool ok)
    {
        var success = LifecycleLabels.TryParse(label, out var status);

        success.Should().Be(ok);
        if (ok) status.Should().Be(expected);
    }

    [Theory]
    [InlineData("agent-taro:pending", true)]
    [InlineData("agent-taro:enqueued", true)]
    [InlineData("agent-taro:in-progress", true)]
    [InlineData("agent-taro:done", true)]
    [InlineData("agent-taro:failed", true)]
    [InlineData("agent-taro:waiting", true)]
    [InlineData("agent-taro:shortfall", true)]
    [InlineData("agent-smith:failed", true)]
    [InlineData("agent-taro:init", false)]               // operator trigger label (p0133)
    [InlineData("agent-taro:bug", false)]                // operator trigger label
    [InlineData("agent-taro:no-test-adaption", false)]   // existing triage-override convention
    [InlineData("agent-taro:skip:tester", false)]        // existing triage-override convention
    [InlineData("agent-taro:bogus", false)]
    [InlineData("bug", false)]
    public void IsLifecycleLabel_OnlyClosedSetMatches_OperatorPrefixedLabelsPassThrough(string label, bool expected)
    {
        LifecycleLabels.IsLifecycleLabel(label).Should().Be(expected);
    }

    [Fact]
    public void TheTicketLabel_ForShortfall_RoundTripsThroughTheClosedSet()
    {
        // p0439: the label is a member of the closed set, so the parser and the
        // lifecycle_status_names key both know it — never an operator-defined tag.
        var label = LifecycleLabels.For(TicketLifecycleStatus.Shortfall);

        LifecycleLabels.TryParse(label, out var parsed).Should().BeTrue();
        parsed.Should().Be(TicketLifecycleStatus.Shortfall);
        LifecycleLabels.TryParseName("Shortfall", out var named).Should().BeTrue();
        named.Should().Be(TicketLifecycleStatus.Shortfall);
    }
}
