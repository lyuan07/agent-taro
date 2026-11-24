namespace AgentSmith.Server.Services.Sandbox;

/// <summary>
/// 2026-10-25-c5a7b: reads the Docker sandbox backend's server environment into
/// <see cref="DockerSandboxOptions"/>. Taken out of the registrations so their file stays one
/// responsibility; a new deployment-topology variable is read here.
/// </summary>
public sealed class DockerSandboxOptionsReader(Func<string, string?> environment)
{
    public DockerSandboxOptionsReader() : this(Environment.GetEnvironmentVariable)
    {
    }

    public DockerSandboxOptions Read() => new()
    {
        RedisUrl = environment("REDIS_URL") ?? "redis:6379",
        DockerSocketUri = environment("DOCKER_HOST") ?? DockerSocketUriResolver.DefaultSocket,
        Network = environment("DOCKER_NETWORK") ?? "",
        // p0407: warm package caches are what every run wants; the switch exists for
        // the operator who wants a provably cold restore or is short on disk.
        PackageCacheEnabled = !bool.TryParse(environment("SANDBOX_PACKAGE_CACHE"), out var cache) || cache,
        FastEditSeccompProfile = ReadSeccompProfile(environment("SANDBOX_FAST_EDIT_SECCOMP_PROFILE")),
        CodexAuthVolume = NamedVolume(environment("SANDBOX_CODEX_AUTH_VOLUME")),
        EgressProxy = SandboxEgressProxy.From(environment("SANDBOX_EGRESS_PROXY"))
    };

    private static string? ReadSeccompProfile(string? path)
    {
        if (NullIfBlank(path) is not { } configuredPath) return null;
        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(configuredPath));
        return System.Text.Json.JsonSerializer.Serialize(document.RootElement);
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NamedVolume(string? value)
    {
        var name = NullIfBlank(value);
        if (name is null) return null;
        if (!char.IsLetterOrDigit(name[0]) || name.Any(c => !char.IsLetterOrDigit(c) && c is not '_' and not '.' and not '-'))
            throw new InvalidOperationException("SANDBOX_CODEX_AUTH_VOLUME must be a Docker named volume, not a path or bind specification.");
        return name;
    }
}
