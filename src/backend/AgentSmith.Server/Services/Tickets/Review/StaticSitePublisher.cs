using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Tickets.Review;

public sealed class StaticSitePublisher(ISourceProviderFactory sources)
{
    public async Task<TicketReviewActionView> PublishAsync(
        ResolvedProject project, StaticSitePublishConfig publish, CancellationToken cancellationToken)
    {
        var repo = project.Repos.FirstOrDefault(item =>
            string.Equals(item.Name, publish.Repo, StringComparison.OrdinalIgnoreCase));
        if (repo is null) return Failed($"Publish repository '{publish.Repo}' is not configured.");
        if (publish.Files.Count == 0) return Failed("No publish files are configured.");
        var provider = sources.Create(repo);
        var files = new List<RepoFile>();
        foreach (var file in publish.Files)
        {
            if (!SafeRelativePath(file)) return Failed($"Publish path '{file}' is not safe.");
            var sourcePath = string.IsNullOrWhiteSpace(publish.SourceDirectory)
                ? file : publish.SourceDirectory.TrimEnd('/') + "/" + file;
            var content = await provider.TryReadFileAsync(sourcePath, cancellationToken);
            if (content is null) return Failed($"Publish source '{sourcePath}' was not found after merge.");
            files.Add(new(file, content));
        }
        var write = await provider.WriteFilesToBranchAsync(new(publish.Branch), files,
            "Publish approved Agent Taro change", cancellationToken);
        return write.Written
            ? new(true, "The approved site was published.", Merged: true, Published: true)
            : Failed(write.Error ?? "The publish branch could not be updated.", merged: true);
    }

    private static bool SafeRelativePath(string path) =>
        !string.IsNullOrWhiteSpace(path) && !Path.IsPathRooted(path)
        && !path.Split('/', StringSplitOptions.RemoveEmptyEntries).Contains("..", StringComparer.Ordinal);

    private static TicketReviewActionView Failed(string message, bool merged = false) =>
        new(false, message, Merged: merged);
}
