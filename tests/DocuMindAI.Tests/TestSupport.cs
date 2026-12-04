using System.Net;
using System.Text;
using DocuMindAI.Web.Data;
using DocuMindAI.Web.Models.Configuration;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace DocuMindAI.Tests;

internal static class TestSupport
{
    public static IOptions<RagOptions> Rag(
        int chunkSize = 800,
        int overlap = 120,
        int topK = 5,
        double threshold = 0.28,
        long uploadLimitBytes = 15 * 1024 * 1024) =>
        Options.Create(new RagOptions
        {
            ChunkTokenEstimate = chunkSize,
            ChunkOverlapTokenEstimate = overlap,
            TopK = topK,
            MinimumRelevance = threshold,
            UploadLimitBytes = uploadLimitBytes
        });

    public static IOptions<OllamaOptions> Ollama(int dimensions = 3) =>
        Options.Create(new OllamaOptions { BaseUrl = "http://localhost:11434/", EmbeddingDimension = dimensions, TimeoutSeconds = 2 });

    public static HttpClient Client(Func<HttpRequestMessage, HttpResponseMessage> response) => new(new StubHandler(response)) { BaseAddress = new Uri("http://localhost:11434/") };

    public static IFormFile FormFile(
        string content,
        string fileName,
        string contentType = "text/plain") =>
        BinaryFormFile(Encoding.UTF8.GetBytes(content), fileName, contentType);

    public static IFormFile BinaryFormFile(
        byte[] content,
        string fileName,
        string contentType = "application/octet-stream")
    {
        var stream = new MemoryStream(content);
        return new FormFile(stream, 0, content.Length, "file", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    public static ApplicationDbContext CreateSqliteContext(SqliteConnection connection)
    {
        var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        context.Database.EnsureCreated();
        return context;
    }

    public static NullLogger<T> Logger<T>() => NullLogger<T>.Instance;
}

internal sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(response(request));
}

internal sealed class ThrowingHandler(Exception exception) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromException<HttpResponseMessage>(exception);
}

internal static class Responses
{
    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}

internal sealed class TestWebHostEnvironment(string contentRootPath) : IWebHostEnvironment
{
    public string ApplicationName { get; set; } = "DocuMindAI.Tests";
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    public string WebRootPath { get; set; } = string.Empty;
    public string EnvironmentName { get; set; } = "Testing";
    public string ContentRootPath { get; set; } = contentRootPath;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
