using System.Text.Json;
using DocuMindAI.Web.Models.Entities;
using DocuMindAI.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DocuMindAI.Tests.Processing;

public class DocumentStorageAndProcessingTests
{
    [Fact]
    public async Task Storage_uses_a_random_internal_name_and_never_uses_the_uploaded_path()
    {
        var root = CreateRoot();
        try
        {
            var storage = CreateStorage(root);
            var upload = await storage.SaveAsync(TestSupport.FormFile("private notes", "..\\..\\private.txt"));

            Assert.Equal("private.txt", upload.OriginalFileName);
            Assert.EndsWith(".txt", upload.StoredFileName, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("private", upload.StoredFileName, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(storage.GetPhysicalPath(upload.StoredFileName)));

            await storage.DeleteAsync(upload.StoredFileName);
            Assert.False(File.Exists(storage.GetPhysicalPath(upload.StoredFileName)));
            Assert.Throws<InvalidOperationException>(() => storage.GetPhysicalPath("../outside.txt"));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task Storage_rejects_oversized_binary_and_invalid_pdf_uploads()
    {
        var root = CreateRoot();
        try
        {
            var storage = new DocumentStorageService(
                new TestWebHostEnvironment(root),
                TestSupport.Rag(uploadLimitBytes: 8),
                TestSupport.Logger<DocumentStorageService>());

            await Assert.ThrowsAsync<FileValidationException>(() =>
                storage.SaveAsync(TestSupport.FormFile("too large", "notes.txt")));

            var normalStorage = CreateStorage(root);
            await Assert.ThrowsAsync<FileValidationException>(() =>
                normalStorage.SaveAsync(TestSupport.BinaryFormFile([0, 1, 2], "notes.txt")));
            await Assert.ThrowsAsync<FileValidationException>(() =>
                normalStorage.SaveAsync(TestSupport.FormFile("not a PDF", "notes.pdf", "application/pdf")));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task Processing_persists_valid_chunks_and_embeddings()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = TestSupport.CreateSqliteContext(connection);
        var root = CreateRoot();
        try
        {
            var storage = CreateStorage(root);
            var upload = await storage.SaveAsync(TestSupport.FormFile("one two three four", "guide.txt"));
            var user = new ApplicationUser { Id = "owner", UserName = "owner@example.com", NormalizedUserName = "OWNER@EXAMPLE.COM" };
            var document = new Document { UserId = user.Id, OriginalFileName = upload.OriginalFileName, StoredFileName = upload.StoredFileName, FileExtension = upload.FileExtension, ContentType = upload.ContentType, FileSize = upload.FileSize };
            db.AddRange(user, document);
            await db.SaveChangesAsync();
            var processor = CreateProcessor(db, storage, TestSupport.Client(_ => Responses.Json("{\"embeddings\":[[1,2,3]]}")));

            var result = await processor.ProcessAsync(document.Id, user.Id);
            var persisted = await db.Documents.Include(item => item.Chunks).SingleAsync();

            Assert.True(result.Succeeded);
            Assert.Equal(ProcessingStatus.Processed, persisted.ProcessingStatus);
            Assert.Equal(1, persisted.TotalChunks);
            var chunk = Assert.Single(persisted.Chunks);
            Assert.Equal(new float[] { 1, 2, 3 }, JsonSerializer.Deserialize<float[]>(chunk.EmbeddingJson));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task Processing_marks_document_failed_when_embedding_generation_fails()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = TestSupport.CreateSqliteContext(connection);
        var root = CreateRoot();
        try
        {
            var storage = CreateStorage(root);
            var upload = await storage.SaveAsync(TestSupport.FormFile("some content", "guide.txt"));
            var user = new ApplicationUser { Id = "owner", UserName = "owner@example.com", NormalizedUserName = "OWNER@EXAMPLE.COM" };
            var document = new Document { UserId = user.Id, OriginalFileName = upload.OriginalFileName, StoredFileName = upload.StoredFileName, FileExtension = upload.FileExtension, ContentType = upload.ContentType, FileSize = upload.FileSize };
            db.AddRange(user, document);
            await db.SaveChangesAsync();
            var processor = CreateProcessor(db, storage, TestSupport.Client(_ => Responses.Json("{}", System.Net.HttpStatusCode.ServiceUnavailable)));

            var result = await processor.ProcessAsync(document.Id, user.Id);
            var persisted = await db.Documents.SingleAsync();

            Assert.False(result.Succeeded);
            Assert.Equal(ProcessingStatus.Failed, persisted.ProcessingStatus);
            Assert.NotNull(persisted.ProcessingError);
            Assert.NotEmpty(persisted.ProcessingError!);
            Assert.Equal(0, persisted.TotalChunks);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static string CreateRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), $"documind-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        return root;
    }

    private static DocumentStorageService CreateStorage(string root) => new(
        new TestWebHostEnvironment(root),
        TestSupport.Rag(),
        TestSupport.Logger<DocumentStorageService>());

    private static DocumentProcessingService CreateProcessor(
        DocuMindAI.Web.Data.ApplicationDbContext db,
        DocumentStorageService storage,
        HttpClient client) => new(
            db,
            storage,
            new DocumentExtractionService(TestSupport.Logger<DocumentExtractionService>()),
            new TextChunkingService(TestSupport.Rag()),
            new OllamaEmbeddingService(client, TestSupport.Ollama(), TestSupport.Logger<OllamaEmbeddingService>()),
            TestSupport.Logger<DocumentProcessingService>());
}
