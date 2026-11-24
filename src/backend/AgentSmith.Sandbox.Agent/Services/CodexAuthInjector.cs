namespace AgentSmith.Sandbox.Agent.Services;

/// <summary>Stages Docker's persistent Codex credential in the job-private shared volume.</summary>
internal sealed class CodexAuthInjector(
    string sourcePath = CodexAuthInjector.DefaultSourcePath)
{
    public const string DefaultSourcePath = "/run/agentsmith/codex-auth/auth.json";
    public const string SharedDirectoryName = "codex-auth";
    public const string FileName = "auth.json";

    public void CopyIfPresent(string sharedDirectory)
    {
        if (!File.Exists(sourcePath)) return;
        var targetDirectory = Path.Combine(sharedDirectory, SharedDirectoryName);
        Directory.CreateDirectory(targetDirectory);
        var target = Path.Combine(targetDirectory, FileName);
        File.Copy(sourcePath, target, overwrite: true);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(target,
                UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
    }
}
