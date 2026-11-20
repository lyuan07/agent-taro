namespace AgentSmith.Server.Services;

/// <summary>
/// Prints the Agent Taro banner on startup, followed by the binary's release version.
/// </summary>
internal static class DispatcherBanner
{
    public static void Print()
    {
        var original = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine(@"
  ╔════════════════════════════════════════════════════╗
  ║                    AGENT TARO                      ║
  ╚════════════════════════════════════════════════════╝");
        Console.ForegroundColor = ConsoleColor.DarkGreen;
        Console.WriteLine($"  Dispatcher · v{ReadVersion()} · Slack / Teams · Redis Streams · Docker / K8s Jobs\n");
        Console.ForegroundColor = original;
    }

    private static string ReadVersion()
    {
        try
        {
            const string fileName = "version.txt";
            if (File.Exists(Path.Combine("/app", fileName)))
                return File.ReadAllText(Path.Combine("/app", fileName)).Trim();
            var dir = AppContext.BaseDirectory;
            for (var i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                var candidate = Path.Combine(dir, fileName);
                if (File.Exists(candidate))
                    return File.ReadAllText(candidate).Trim();
                dir = Path.GetDirectoryName(dir)!;
            }
        }
        catch { /* fall through to unknown */ }
        return "<unknown>";
    }
}
