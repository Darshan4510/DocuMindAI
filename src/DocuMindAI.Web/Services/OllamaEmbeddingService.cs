using System.Net.Http.Json;
using System.Text.Json;
using DocuMindAI.Web.Models.Configuration;
using Microsoft.Extensions.Options;

namespace DocuMindAI.Web.Services;

public sealed class OllamaEmbeddingService(HttpClient httpClient, IOptions<OllamaOptions> options, ILogger<OllamaEmbeddingService> logger)
{
    public async Task<float[]> GetEmbeddingAsync(string input, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new OllamaServiceException("Cannot create an embedding for empty text.");
        }

        try
        {
            using var response = await httpClient.PostAsJsonAsync("api/embed", new { model = options.Value.EmbeddingModel, input }, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Ollama embedding request failed with HTTP {StatusCode}.", response.StatusCode);
                throw new OllamaServiceException("Ollama could not create embeddings. Check that the embedding model is installed and Ollama is running.");
            }

            var payload = await response.Content.ReadFromJsonAsync<EmbedResponse>(cancellationToken: cancellationToken);
            var vector = payload?.Embeddings?.FirstOrDefault();
            ValidateEmbedding(vector);
            return vector!;
        }
        catch (OllamaServiceException)
        {
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new OllamaServiceException("Ollama took too long to create an embedding. Try again when it is available.");
        }
        catch (HttpRequestException exception)
        {
            logger.LogInformation(exception, "Ollama embedding service is unavailable.");
            throw new OllamaServiceException("Ollama is unavailable. Start Ollama and make sure the embedding model is installed.");
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Ollama returned an invalid embedding response.");
            throw new OllamaServiceException("Ollama returned an invalid embedding response.");
        }
    }

    private void ValidateEmbedding(float[]? vector)
    {
        if (vector is null || vector.Length != options.Value.EmbeddingDimension || vector.Any(value => !float.IsFinite(value)))
        {
            throw new OllamaServiceException($"Ollama returned an invalid embedding. Expected {options.Value.EmbeddingDimension} numeric values.");
        }
    }

    private sealed class EmbedResponse
    {
        public float[][]? Embeddings { get; init; }
    }
}

public sealed class OllamaServiceException(string message) : Exception(message);
