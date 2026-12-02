using System.Text.Json;
using DocuMindAI.Web.Data;
using DocuMindAI.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace DocuMindAI.Web.Services;

public sealed class DocumentProcessingService(
    ApplicationDbContext dbContext,
    DocumentStorageService storage,
    DocumentExtractionService extraction,
    TextChunkingService chunking,
    OllamaEmbeddingService embeddings,
    ILogger<DocumentProcessingService> logger)
{
    public async Task<ProcessingResult> ProcessAsync(Guid documentId, string userId, CancellationToken cancellationToken = default)
    {
        var document = await dbContext.Documents
            .Include(item => item.Chunks)
            .SingleOrDefaultAsync(item => item.Id == documentId && item.UserId == userId, cancellationToken);
        if (document is null)
        {
            return ProcessingResult.NotFound;
        }

        document.ProcessingStatus = ProcessingStatus.Processing;
        document.ProcessingError = null;
        document.ProcessedAt = null;
        await dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            var path = storage.GetPhysicalPath(document.StoredFileName);
            if (!File.Exists(path))
            {
                throw new DocumentExtractionException("The stored document file could not be found.");
            }

            var segments = await extraction.ExtractAsync(path, document.FileExtension, cancellationToken);
            var pieces = chunking.Chunk(segments);
            if (pieces.Count == 0)
            {
                throw new DocumentExtractionException("No readable content was available to process.");
            }

            var newChunks = new List<DocumentChunk>(pieces.Count);
            foreach (var piece in pieces)
            {
                var vector = await embeddings.GetEmbeddingAsync(piece.Content, cancellationToken);
                newChunks.Add(new DocumentChunk
                {
                    DocumentId = document.Id,
                    ChunkIndex = piece.Index,
                    Content = piece.Content,
                    PageNumber = piece.PageNumber,
                    SectionTitle = piece.SectionTitle,
                    EmbeddingJson = JsonSerializer.Serialize(vector)
                });
            }

            dbContext.DocumentChunks.RemoveRange(document.Chunks);
            await dbContext.DocumentChunks.AddRangeAsync(newChunks, cancellationToken);
            document.TotalChunks = newChunks.Count;
            document.ProcessingStatus = ProcessingStatus.Processed;
            document.ProcessedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Processed document {DocumentId} into {ChunkCount} chunks.", document.Id, newChunks.Count);
            return new ProcessingResult(true, null);
        }
        catch (Exception exception) when (exception is DocumentExtractionException or OllamaServiceException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "Document processing failed for {DocumentId}.", document.Id);
            document.ProcessingStatus = ProcessingStatus.Failed;
            document.ProcessingError = exception.Message;
            document.TotalChunks = 0;
            await dbContext.SaveChangesAsync(cancellationToken);
            return new ProcessingResult(false, exception.Message);
        }
    }
}

public sealed record ProcessingResult(bool Succeeded, string? Error)
{
    public static ProcessingResult NotFound { get; } = new(false, "Document not found.");
}
