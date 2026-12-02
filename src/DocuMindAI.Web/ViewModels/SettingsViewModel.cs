using DocuMindAI.Web.Services;

namespace DocuMindAI.Web.ViewModels;

public sealed class SettingsViewModel
{
    public string ChatModel { get; init; } = string.Empty;
    public string EmbeddingModel { get; init; } = string.Empty;
    public int EmbeddingDimension { get; init; }
    public long UploadLimitBytes { get; init; }
    public OllamaHealthStatus Ollama { get; init; } = OllamaHealthStatus.Unavailable("Status not checked.");
}
