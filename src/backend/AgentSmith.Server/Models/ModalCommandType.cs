namespace AgentSmith.Server.Models;

/// <summary>
/// The available command types in the Agent Taro Slack modal.
/// </summary>
public enum ModalCommandType
{
    FixBug,
    FixBugNoTests,
    AddFeature,
    SecurityReview,
    MadDiscussion,
    ListTickets,
    CreateTicket,
    InitProject
}
