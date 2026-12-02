
using System.Net.Http.Json;
using System.Text.Json;
using DocuMindAI.Web.Models.Configuration;
using Microsoft.Extensions.Options;

namespace DocuMindAI.Web.Services;

public sealed class OllamaHealthService(
    HttpClient httpClient,
    IOptions<OllamaOptions> options,
    ILogger<OllamaHealthService> logger)
{
    public async Task<OllamaHealthStatus> CheckAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.GetAsync(
                "api/tags",
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return OllamaHealthStatus.Unavailable(
                    "Ollama responded with an error.");
            }

            var payload = await response.Content.ReadFromJsonAsync<TagsResponse>(
                cancellationToken: cancellationToken);

            var installedModels = payload?.Models?
                .Select(model => model.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => NormalizeModelName(name!))
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var configuredChatModel = NormalizeModelName(
                options.Value.ChatModel);

            var configuredEmbeddingModel = NormalizeModelName(
                options.Value.EmbeddingModel);

            var chatInstalled = installedModels.Contains(configuredChatModel);
            var embeddingInstalled = installedModels.Contains(configuredEmbeddingModel);

            logger.LogDebug(
                "Ollama model health check. Installed: {Models}. Chat available: {ChatAvailable}. Embedding available: {EmbeddingAvailable}.",
                string.Join(", ", installedModels),
                chatInstalled,
                embeddingInstalled);

            if (chatInstalled && embeddingInstalled)
            {
                return new OllamaHealthStatus(
                    true,
                    true,
                    true,
                    "Ollama and both configured models are ready.");
            }

            var missingModels = new List<string>();

            if (!chatInstalled)
                missingModels.Add(options.Value.ChatModel);

            if (!embeddingInstalled)
                missingModels.Add(options.Value.EmbeddingModel);

            return new OllamaHealthStatus(
                true,
                chatInstalled,
                embeddingInstalled,
                $"Ollama is running, but these configured models were not found: {string.Join(", ", missingModels)}.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return OllamaHealthStatus.Unavailable(
                "Ollama did not respond in time.");
        }
        catch (HttpRequestException exception)
        {
            logger.LogDebug(exception, "Ollama health check failed.");

            return OllamaHealthStatus.Unavailable(
                "Ollama is not reachable at the configured local address.");
        }
        catch (JsonException exception)
        {
            logger.LogDebug(exception, "Ollama health response was invalid.");

            return OllamaHealthStatus.Unavailable(
                "Ollama returned an invalid status response.");
        }
    }

    private static string NormalizeModelName(string modelName)
    {
        var normalized = modelName.Trim();

        // Ollama reports an untagged model as :latest.
        // Treat "model" and "model:latest" as equivalent.
        var lastSlash = normalized.LastIndexOf('/');
        var lastColon = normalized.LastIndexOf(':');

        if (lastColon <= lastSlash)
        {
            normalized += ":latest";
        }

        return normalized;
    }

    private sealed class TagsResponse
    {
        public TagModel[]? Models { get; init; }
    }

    private sealed class TagModel
    {
        public string? Name { get; init; }
    }
}

public sealed record OllamaHealthStatus(
    bool IsReachable,
    bool ChatModelAvailable,
    bool EmbeddingModelAvailable,
    string Message)
{
    public bool IsReady =>
        IsReachable &&
        ChatModelAvailable &&
        EmbeddingModelAvailable;

    public static OllamaHealthStatus Unavailable(string message) =>
        new(false, false, false, message);
}
