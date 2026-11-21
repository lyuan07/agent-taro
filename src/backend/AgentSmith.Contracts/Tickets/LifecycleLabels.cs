using AgentSmith.Contracts.Models;

namespace AgentSmith.Contracts.Tickets;

/// <summary>
/// Closed set of labels that Agent Taro owns to represent ticket lifecycle status.
/// The `agent-taro:` prefix is a hint that the label belongs to this framework, but
/// `IsLifecycleLabel` only returns true for labels matching one of the seven known
/// statuses — operator-defined labels that share the prefix (e.g. `agent-taro:init`
/// in `pipeline_from_label`) are preserved through transitions and pass the
/// resolution filter unchanged.
/// </summary>
public static class LifecycleLabels
{
    public const string Prefix = "agent-taro:";
    public const string LegacyPrefix = "agent-smith:";

    public static string For(TicketLifecycleStatus status) => WithPrefix(Prefix, status);

    public static string LegacyFor(TicketLifecycleStatus status) => WithPrefix(LegacyPrefix, status);

    private static string WithPrefix(string prefix, TicketLifecycleStatus status) => status switch
    {
        TicketLifecycleStatus.Pending => prefix + "pending",
        TicketLifecycleStatus.Enqueued => prefix + "enqueued",
        TicketLifecycleStatus.InProgress => prefix + "in-progress",
        TicketLifecycleStatus.Done => prefix + "done",
        TicketLifecycleStatus.Failed => prefix + "failed",
        TicketLifecycleStatus.Waiting => prefix + "waiting",
        TicketLifecycleStatus.Shortfall => prefix + "shortfall",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    public static bool IsLifecycleLabel(string label)
        => TryParse(label, out _);

    /// <summary>
    /// Parses a bare lifecycle name (no prefix) such as "in-progress", "In Progress" or
    /// "in_progress" into a status. Used to read operator-supplied config keys in
    /// <c>lifecycle_status_names</c>. Case- and separator-insensitive.
    /// </summary>
    public static bool TryParseName(string? bareName, out TicketLifecycleStatus status)
    {
        status = default;
        if (string.IsNullOrWhiteSpace(bareName)) return false;
        var normalized = bareName.Trim().ToLowerInvariant().Replace(' ', '-').Replace('_', '-');
        return TryParse(Prefix + normalized, out status);
    }

    public static bool TryParse(string label, out TicketLifecycleStatus status)
    {
        status = default;
        if (label is null) return false;

        var prefix = label.StartsWith(Prefix, StringComparison.Ordinal)
            ? Prefix
            : label.StartsWith(LegacyPrefix, StringComparison.Ordinal)
                ? LegacyPrefix
                : null;
        if (prefix is null) return false;

        var suffix = label[prefix.Length..];
        switch (suffix)
        {
            case "pending": status = TicketLifecycleStatus.Pending; return true;
            case "enqueued": status = TicketLifecycleStatus.Enqueued; return true;
            case "in-progress": status = TicketLifecycleStatus.InProgress; return true;
            case "done": status = TicketLifecycleStatus.Done; return true;
            case "failed": status = TicketLifecycleStatus.Failed; return true;
            case "waiting": status = TicketLifecycleStatus.Waiting; return true;
            case "shortfall": status = TicketLifecycleStatus.Shortfall; return true;
            default: return false;
        }
    }
}
