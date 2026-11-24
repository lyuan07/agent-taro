using AgentSmith.Sandbox.Agent.Services;
using FluentAssertions;

namespace AgentSmith.Sandbox.Agent.Tests.Services;

public sealed class CodexAuthInjectorTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("codex-auth-").FullName;

    [Fact]
    public void CopyIfPresent_StagesRootModeCredentialReadableByHardenedSandbox()
    {
        var source = Path.Combine(root, "source", CodexAuthInjector.FileName);
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllText(source, "credential");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(source, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        new CodexAuthInjector(source).CopyIfPresent(Path.Combine(root, "shared"));

        var target = Path.Combine(root, "shared", CodexAuthInjector.SharedDirectoryName,
            CodexAuthInjector.FileName);
        File.ReadAllText(target).Should().Be("credential");
        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(source).Should().Be(
                UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.GetUnixFileMode(target).Should().HaveFlag(UnixFileMode.OtherRead);
            File.GetUnixFileMode(target).Should().NotHaveFlag(UnixFileMode.OtherWrite);
        }
    }

    [Fact]
    public void CopyIfPresent_MissingCredentialLeavesNoStagedDirectory()
    {
        var shared = Path.Combine(root, "shared");

        new CodexAuthInjector(Path.Combine(root, "missing.json")).CopyIfPresent(shared);

        Directory.Exists(Path.Combine(shared, CodexAuthInjector.SharedDirectoryName)).Should().BeFalse();
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
