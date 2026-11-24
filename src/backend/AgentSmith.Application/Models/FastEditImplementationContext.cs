using AgentSmith.Contracts.Commands;
using AgentSmith.Domain.Entities;

namespace AgentSmith.Application.Models;

/// <summary>The one-job Fast edit handoff after checkout and context loading.</summary>
public sealed record FastEditImplementationContext(
    Ticket Ticket,
    Repository Repository,
    PipelineContext Pipeline) : ICommandContext;
