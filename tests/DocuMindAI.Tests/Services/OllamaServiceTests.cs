using DocuMindAI.Web.Services;

namespace DocuMindAI.Tests.Services;

public class OllamaServiceTests
{
    [Fact]
    public async Task Embedding_service_returns_valid_vector()
    {
        var service = new OllamaEmbeddingService(TestSupport.Client(_ => Responses.Json("{\"embeddings\":[[1,2,3]]}")), TestSupport.Ollama(), TestSupport.Logger<OllamaEmbeddingService>());
        Assert.Equal(new float[] { 1, 2, 3 }, await service.GetEmbeddingAsync("hello"));
    }

    [Fact]
    public async Task Embedding_service_rejects_dimension_mismatch()
    {
        var service = new OllamaEmbeddingService(TestSupport.Client(_ => Responses.Json("{\"embeddings\":[[1,2]]}")), TestSupport.Ollama(), TestSupport.Logger<OllamaEmbeddingService>());
        var exception = await Assert.ThrowsAsync<OllamaServiceException>(() => service.GetEmbeddingAsync("hello"));
        Assert.Contains("Expected 3", exception.Message);
    }

    [Fact]
    public async Task Embedding_service_handles_connection_failure()
    {
        var client = new HttpClient(new ThrowingHandler(new HttpRequestException("offline"))) { BaseAddress = new Uri("http://localhost:11434/") };
        var service = new OllamaEmbeddingService(client, TestSupport.Ollama(), TestSupport.Logger<OllamaEmbeddingService>());
        var exception = await Assert.ThrowsAsync<OllamaServiceException>(() => service.GetEmbeddingAsync("hello"));
        Assert.Contains("unavailable", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Embedding_service_handles_timeout_and_invalid_payload()
    {
        var timeoutClient = new HttpClient(new ThrowingHandler(new TaskCanceledException())) { BaseAddress = new Uri("http://localhost:11434/") };
        var timeoutService = new OllamaEmbeddingService(timeoutClient, TestSupport.Ollama(), TestSupport.Logger<OllamaEmbeddingService>());
        await Assert.ThrowsAsync<OllamaServiceException>(() => timeoutService.GetEmbeddingAsync("hello"));
        var invalidService = new OllamaEmbeddingService(TestSupport.Client(_ => Responses.Json("{not-json}")), TestSupport.Ollama(), TestSupport.Logger<OllamaEmbeddingService>());
        await Assert.ThrowsAsync<OllamaServiceException>(() => invalidService.GetEmbeddingAsync("hello"));
    }

    [Fact]
    public async Task Chat_service_returns_content_and_handles_model_error()
    {
        var good = new OllamaChatService(TestSupport.Client(_ => Responses.Json("{\"message\":{\"content\":\"Grounded answer\"}}")), TestSupport.Ollama(), TestSupport.Logger<OllamaChatService>());
        Assert.Equal("Grounded answer", await good.CompleteAsync("system", "question"));
        var bad = new OllamaChatService(TestSupport.Client(_ => Responses.Json("{}", System.Net.HttpStatusCode.InternalServerError)), TestSupport.Ollama(), TestSupport.Logger<OllamaChatService>());
        await Assert.ThrowsAsync<OllamaServiceException>(() => bad.CompleteAsync("system", "question"));
    }
}
