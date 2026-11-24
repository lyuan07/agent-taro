using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Entities;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>Places every downloadable ticket attachment in the Codex workspace.</summary>
public sealed class FastEditAttachmentMaterializer(
    ITicketDocumentMaterializer documents,
    ISandboxBinaryFileWriter bytes)
{
    public async Task<FastEditAttachments> MaterializeAsync(
        ISandbox sandbox, PipelineContext pipeline, string runRecordDir, CancellationToken ct)
    {
        var sourceDocuments = List<TicketDocumentAttachment>(pipeline, ContextKeys.TicketDocuments);
        var materialized = await documents.MaterializeAsync(sandbox, runRecordDir, sourceDocuments, ct);
        var images = await MaterializeImagesAsync(sandbox, pipeline, runRecordDir, ct);
        var refs = List<AttachmentRef>(pipeline, ContextKeys.TicketAttachmentRefs);
        return new FastEditAttachments(materialized, images, MasterPipelineFacts.OtherBinaries(refs, materialized));
    }

    private async Task<IReadOnlyList<string>> MaterializeImagesAsync(
        ISandbox sandbox, PipelineContext pipeline, string runRecordDir, CancellationToken ct)
    {
        var paths = new List<string>();
        var images = List<TicketImageAttachment>(pipeline, ContextKeys.Attachments);
        for (var i = 0; i < images.Count; i++)
        {
            var name = $"{i + 1:D2}-{SafeName(images[i].Ref.FileName)}";
            var path = $"{runRecordDir}/attachments/{name}";
            var failure = await bytes.WriteAsync(
                sandbox, $"{runRecordDir}/attachments", name, images[i].Content, ct);
            if (failure is not null)
                throw new InvalidOperationException($"Fast edit image attachment could not be materialized: {failure}");
            paths.Add(path);
        }
        return paths;
    }

    private static IReadOnlyList<T> List<T>(PipelineContext pipeline, string key) =>
        pipeline.TryGet<IReadOnlyList<T>>(key, out var values) && values is not null ? values : [];

    private static string SafeName(string value)
    {
        var name = Path.GetFileName(value);
        var safe = new string(name.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_').ToArray());
        return string.IsNullOrWhiteSpace(safe) ? "image" : safe.TrimStart('.');
    }
}
