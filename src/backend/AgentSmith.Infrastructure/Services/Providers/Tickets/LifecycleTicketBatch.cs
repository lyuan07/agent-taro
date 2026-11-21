using AgentSmith.Domain.Entities;

namespace AgentSmith.Infrastructure.Services.Providers.Tickets;

/// <summary>Reads each historical lifecycle label separately for tracker APIs whose label filters
/// are AND-only, then returns each ticket once.</summary>
internal static class LifecycleTicketBatch
{
    public static async Task<IReadOnlyList<Ticket>> ReadAsync(
        IReadOnlyList<string> labels,
        Func<string, Task<IReadOnlyList<Ticket>>> read)
    {
        var tickets = new Dictionary<string, Ticket>(StringComparer.Ordinal);
        foreach (var label in labels)
            foreach (var ticket in await read(label))
                tickets.TryAdd(ticket.Id.Value, ticket);
        return [.. tickets.Values];
    }
}
