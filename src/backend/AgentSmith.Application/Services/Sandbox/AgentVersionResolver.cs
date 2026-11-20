using AgentSmith.Contracts.Models.Configuration;
using Microsoft.Extensions.Options;

namespace AgentSmith.Application.Services.Sandbox;

/// <summary>
/// Resolves one installation-wide sandbox-agent tag for every Agent Taro project.
/// <para>
/// The image the tag belongs to is OUR carrier image, not anything a customer builds: its
/// name is a compiled-in constant and only the registry and the tag are configurable.
/// The installation may pin one version or derive it from the server release. Projects do not
/// override it: every current and future project must run the same sandbox protocol until the
/// product adds an explicit, reviewed per-project upgrade workflow.
/// </para>
/// <para>
/// The derived tag is <see cref="BuildIdentity.Version"/>, which is version.txt as it stood
/// when the server image was built — always a tag the publish workflow released, because
/// that is the commit where the semver tags were applied. On a non-release trunk build the
/// server is newer than the agent at that tag, and that is fine: what has to match is the
/// wire protocol, not the release.
/// </para>
/// </summary>
public sealed class AgentVersionResolver(
    IOptions<SandboxGlobalConfig> globalConfig, BuildIdentity build) : IAgentVersionResolver
{
    public AgentVersionChoice Resolve(ResolvedProject projectConfig)
    {
        if (!string.IsNullOrWhiteSpace(projectConfig.Sandbox?.AgentVersion))
            throw ProjectOverrideNotSupported(projectConfig.Name);

        var pinned = globalConfig.Value.AgentVersion;
        if (!string.IsNullOrEmpty(pinned))
            return new AgentVersionChoice(pinned, build.Version, IsPinned: true);

        var derived = build.Version?.Trim();
        if (string.IsNullOrEmpty(derived)) throw UndeducibleVersion();
        return new AgentVersionChoice(derived!, build.Version, IsPinned: false);
    }

    // The only remaining fail-loud: a server that cannot name its own release has nothing
    // to derive from. That is a hand-built binary, never a published image — the publish
    // workflow stamps the release into both halves — so the message names the way out.
    private static InvalidOperationException UndeducibleVersion() =>
        new("The sandbox agent version is normally derived from the release this server is, "
            + $"but this build carries no {BuildIdentity.VersionVariable} — it was not built by "
            + "the publish workflow. Set the installation-wide 'deployment.version' in "
            + "agentsmith.yml to name the published tag every Agent Taro project uses.");

    private static InvalidOperationException ProjectOverrideNotSupported(string project) =>
        new($"Project '{project}' sets sandbox.agent_version, but Agent Taro currently uses "
            + "one installation-wide sandbox version. Remove the project override and set "
            + "deployment.version instead.");
}
