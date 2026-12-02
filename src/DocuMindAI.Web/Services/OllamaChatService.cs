using System.Net.Http.Json;
using System.Text.Json;
using DocuMindAI.Web.Models.Configuration;
using Microsoft.Extensions.Options;

namespace DocuMindAI.Web.Services;

public sealed class OllamaChatService(HttpClient httpClient, IOptions<OllamaOptions> options, ILogger<OllamaChatService> logger)
{
    public async Task<string> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new
            {
                model = options.Value.ChatModel,
                stream = false,
                messages = new[] { new { role = "system", content = systemPrompt }, new { role = "user", content = userPrompt } }
            };
            using var response = await httpClient.PostAsJsonAsync("api/chat", request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Ollama chat request failed with HTTP {StatusCode}.", response.StatusCode);
                throw new OllamaServiceException("Ollama could not answer this question. Check that the chat model is installed and running.");
            }

            var payload = await response.Content.ReadFromJsonAsync<ChatResponse>(cancellationToken: cancellationToken);
            var content = payload?.Message?.Content?.Trim();
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new OllamaServiceException("Ollama returned an empty response.");
            }

            return content;
        }
        catch (OllamaServiceException)
        {
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new OllamaServiceException("Ollama took too long to answer. Please try again.");
        }
        catch (HttpRequestException exception)
        {
            logger.LogInformation(exception, "Ollama chat service is unavailable.");
            throw new OllamaServiceException("Ollama is unavailable. Start Ollama and make sure the chat model is installed.");
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Ollama returned an invalid chat response.");
            throw new OllamaServiceException("Ollama returned an invalid response.");
        }
    }

    private sealed class ChatResponse
    {
        public ChatMessagePayload? Message { get; init; }
    }

    private sealed class ChatMessagePayload
    {
        public string? Content { get; init; }
    }
}
