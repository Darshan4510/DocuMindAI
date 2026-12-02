using System.Text.Json;
using DocuMindAI.Web.Models.Entities;
using DocuMindAI.Web.Data;
using DocuMindAI.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DocuMindAI.Tests.Retrieval;

public class RetrievalServiceTests
{
    [Fact]
    public async Task Retrieval_ranks_results_limits_top_k_and_isolates_users()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = TestSupport.CreateSqliteContext(connection);
        await SeedAsync(db);
        var service = new RetrievalService(db, new VectorSimilarityService(), TestSupport.Rag(topK: 2, threshold: 0.1), TestSupport.Logger<RetrievalService>());

        var result = await service.RetrieveAsync("user-one", [1, 0, 0]);

        Assert.Equal(2, result.Count);
        Assert.Equal(new[] { "best", "next" }, result.Select(item => item.Content));
        Assert.All(result, item => Assert.Equal("alpha.txt", item.DocumentName));
    }

    [Fact]
    public async Task Retrieval_returns_no_results_below_relevance_threshold()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = TestSupport.CreateSqliteContext(connection);
        await SeedAsync(db);
        var service = new RetrievalService(db, new VectorSimilarityService(), TestSupport.Rag(threshold: .99), TestSupport.Logger<RetrievalService>());

        var result = await service.RetrieveAsync("user-one", [-1, -1, 0]);

        Assert.Empty(result);
    }

    [Fact]
    public async Task RAG_does_not_call_chat_when_evidence_is_insufficient()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = TestSupport.CreateSqliteContext(connection);
        await SeedAsync(db);
        var embeddings = new OllamaEmbeddingService(TestSupport.Client(_ => Responses.Json("{\"embeddings\":[[-1,-1,0]]}")), TestSupport.Ollama(), TestSupport.Logger<OllamaEmbeddingService>());
        var retrieval = new RetrievalService(db, new VectorSimilarityService(), TestSupport.Rag(threshold: .99), TestSupport.Logger<RetrievalService>());
        var chat = new OllamaChatService(TestSupport.Client(_ => throw new InvalidOperationException("Chat should not run")), TestSupport.Ollama(), TestSupport.Logger<OllamaChatService>());
        var rag = new RagService(embeddings, retrieval, chat);

        var answer = await rag.AnswerAsync("user-one", "What is the answer?");

        Assert.Equal(RagService.InsufficientEvidenceMessage, answer.Content);
        Assert.Empty(answer.Sources);
    }

    [Fact]
    public void RAG_prompt_includes_actual_source_identifiers_and_untrusted_evidence_boundaries()
    {
        var rag = CreateRag();
        var prompt = rag.BuildPrompt("What changed?", [new RetrievedChunk(Guid.NewGuid(), Guid.NewGuid(), "policy.pdf", "Source content", 7, null, .9)]);
        Assert.Contains("Question: What changed?", prompt);
        Assert.Contains("policy.pdf, page 7", prompt);
        Assert.Contains("<document-evidence>", prompt);
        Assert.Contains("Source content", prompt);
    }

    private static RagService CreateRag()
    {
        var embeddings = new OllamaEmbeddingService(TestSupport.Client(_ => Responses.Json("{\"embeddings\":[[1,0,0]]}")), TestSupport.Ollama(), TestSupport.Logger<OllamaEmbeddingService>());
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite("Data Source=:memory:").Options);
        var retrieval = new RetrievalService(db, new VectorSimilarityService(), TestSupport.Rag(), TestSupport.Logger<RetrievalService>());
        var chat = new OllamaChatService(TestSupport.Client(_ => Responses.Json("{\"message\":{\"content\":\"unused\"}}")), TestSupport.Ollama(), TestSupport.Logger<OllamaChatService>());
        return new RagService(embeddings, retrieval, chat);
    }

    private static async Task SeedAsync(DocuMindAI.Web.Data.ApplicationDbContext db)
    {
        var mine = new ApplicationUser { Id = "user-one", UserName = "one@example.com", NormalizedUserName = "ONE@EXAMPLE.COM", Email = "one@example.com", NormalizedEmail = "ONE@EXAMPLE.COM" };
        var other = new ApplicationUser { Id = "user-two", UserName = "two@example.com", NormalizedUserName = "TWO@EXAMPLE.COM", Email = "two@example.com", NormalizedEmail = "TWO@EXAMPLE.COM" };
        var mineDocument = new Document { UserId = mine.Id, OriginalFileName = "alpha.txt", StoredFileName = "a.txt", FileExtension = ".txt", ProcessingStatus = ProcessingStatus.Processed };
        var otherDocument = new Document { UserId = other.Id, OriginalFileName = "private.txt", StoredFileName = "b.txt", FileExtension = ".txt", ProcessingStatus = ProcessingStatus.Processed };
        db.AddRange(mine, other, mineDocument, otherDocument);
        db.AddRange(
            new DocumentChunk { Document = mineDocument, ChunkIndex = 0, Content = "best", EmbeddingJson = JsonSerializer.Serialize(new float[] { 1, 0, 0 }) },
            new DocumentChunk { Document = mineDocument, ChunkIndex = 1, Content = "next", EmbeddingJson = JsonSerializer.Serialize(new float[] { .8f, .2f, 0 }) },
            new DocumentChunk { Document = mineDocument, ChunkIndex = 2, Content = "low", EmbeddingJson = JsonSerializer.Serialize(new float[] { 0, 1, 0 }) },
            new DocumentChunk { Document = otherDocument, ChunkIndex = 0, Content = "secret", EmbeddingJson = JsonSerializer.Serialize(new float[] { 1, 0, 0 }) });
        await db.SaveChangesAsync();
    }
}
