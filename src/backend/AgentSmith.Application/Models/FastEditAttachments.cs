using AgentSmith.Contracts.Models;
using AgentSmith.Domain.Entities;

namespace AgentSmith.Application.Models;

/// <summary>Ticket material that the Codex process can address as workspace paths.</summary>
public sealed record FastEditAttachments(
    IReadOnlyList<MaterializedTicketDocument> Documents,
    IReadOnlyList<string> Images,
    IReadOnlyList<AttachmentRef> OtherBinaries);
