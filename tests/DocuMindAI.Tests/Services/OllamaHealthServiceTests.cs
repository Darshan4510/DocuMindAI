using DocuMindAI.Web.Services;

namespace DocuMindAI.Tests.Services;

public class OllamaHealthServiceTests
{
    [Fact]
    public async Task Health_service_recognizes_configured_models_including_latest_aliases()
    {
        var service = new OllamaHealthService(
            TestSupport.Client(_ => Responses.Json("{\"models\":[{\"name\":\"llama3.2:3b\"},{\"name\":\"nomic-embed-text:latest\"}]}")),
            TestSupport.Ollama(),
            TestSupport.Logger<OllamaHealthService>());

        var status = await service.CheckAsync();

        Assert.True(status.IsReady);
        Assert.True(status.ChatModelAvailable);
        Assert.True(status.EmbeddingModelAvailable);
    }

    [Fact]
    public async Task Health_service_reports_a_missing_model_without_crashing_the_site()
    {
        var service = new OllamaHealthService(
            TestSupport.Client(_ => Responses.Json("{\"models\":[{\"name\":\"llama3.2:3b\"}]}")),
            TestSupport.Ollama(),
            TestSupport.Logger<OllamaHealthService>());

        var status = await service.CheckAsync();

        Assert.True(status.IsReachable);
        Assert.True(status.ChatModelAvailable);
        Assert.False(status.EmbeddingModelAvailable);
        Assert.False(status.IsReady);
        Assert.Contains("nomic-embed-text", status.Message);
    }

    [Fact]
    public async Task Health_service_returns_safe_offline_status_for_connection_failure()
    {
        var client = new HttpClient(new ThrowingHandler(new HttpRequestException("offline")))
        {
            BaseAddress = new Uri("http://localhost:11434/")
        };
        var service = new OllamaHealthService(
            client,
            TestSupport.Ollama(),
            TestSupport.Logger<OllamaHealthService>());

        var status = await service.CheckAsync();

        Assert.False(status.IsReachable);
        Assert.False(status.IsReady);
        Assert.Contains("not reachable", status.Message);
    }
}
