
using System.Text.Json;
using DocuMindAI.Web.Data;
using DocuMindAI.Web.Models.Configuration;
using DocuMindAI.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DocuMindAI.Web.Services;

public sealed class RetrievalService(
    ApplicationDbContext dbContext,
    VectorSimilarityService similarity,
    IOptions<RagOptions> options,
    ILogger<RetrievalService> logger)
{
    // Backward-compatible method: retrieves from all processed user documents.
    public Task<IReadOnlyList<RetrievedChunk>> RetrieveAsync(
        string userId,
        IReadOnlyList<float> queryEmbedding,
        CancellationToken cancellationToken = default)
    {
        return RetrieveAsync(userId, queryEmbedding, null, cancellationToken);
    }

    // When selectedDocumentIds is null, all processed user documents are searched.
    // When IDs are supplied, only those documents are searched.
    public async Task<IReadOnlyList<RetrievedChunk>> RetrieveAsync(
        string userId,
        IReadOnlyList<float> queryEmbedding,
        IReadOnlyCollection<Guid>? selectedDocumentIds,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) ||
            queryEmbedding.Count == 0 ||
            queryEmbedding.Any(value => !float.IsFinite(value)))
        {
            return [];
        }

        if (selectedDocumentIds is { Count: 0 })
        {
            return [];
        }

        var query = dbContext.DocumentChunks
            .AsNoTracking()
            .Where(chunk =>
                chunk.Document != null &&
                chunk.Document.UserId == userId &&
                chunk.Document.ProcessingStatus == ProcessingStatus.Processed);

        if (selectedDocumentIds is not null)
        {
            query = query.Where(chunk => selectedDocumentIds.Contains(chunk.DocumentId));
        }

        var chunks = await query
            .Select(chunk => new CandidateChunk(
                chunk.Id,
                chunk.DocumentId,
                chunk.Document!.OriginalFileName,
                chunk.Content,
                chunk.PageNumber,
                chunk.SectionTitle,
                chunk.EmbeddingJson))
            .ToListAsync(cancellationToken);

        var candidates = new List<RetrievedChunk>();

        foreach (var chunk in chunks)
        {
            try
            {
                var embedding = JsonSerializer.Deserialize<float[]>(chunk.EmbeddingJson);
                var score = similarity.CosineSimilarity(queryEmbedding, embedding);

                if (double.IsFinite(score) &&
                    score >= options.Value.MinimumRelevance)
                {
                    candidates.Add(new RetrievedChunk(
                        chunk.Id,
                        chunk.DocumentId,
                        chunk.DocumentName,
                        chunk.Content,
                        chunk.PageNumber,
                        chunk.SectionTitle,
                        score));
                }
            }
            catch (JsonException exception)
            {
                logger.LogWarning(
                    exception,
                    "Ignoring invalid stored embedding for chunk {ChunkId}.",
                    chunk.Id);
            }
        }

        return candidates
            .OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.DocumentName, StringComparer.OrdinalIgnoreCase)
            .Take(Math.Max(1, options.Value.TopK))
            .ToList();
    }

    private sealed record CandidateChunk(
        Guid Id,
        Guid DocumentId,
        string DocumentName,
        string Content,
        int? PageNumber,
        string? SectionTitle,
        string EmbeddingJson);
}

public sealed record RetrievedChunk(
    Guid ChunkId,
    Guid DocumentId,
    string DocumentName,
    string Content,
    int? PageNumber,
    string? SectionTitle,
    double Score)
{
    public string ReferenceLabel => PageNumber.HasValue
        ? $"{DocumentName}, page {PageNumber}"
        : !string.IsNullOrWhiteSpace(SectionTitle)
            ? $"{DocumentName}, {SectionTitle}"
            : DocumentName;
}
