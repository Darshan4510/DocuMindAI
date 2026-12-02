using DocuMindAI.Web.Services;

namespace DocuMindAI.Web.ViewModels;

public sealed class DashboardViewModel
{
    public int TotalDocuments { get; init; }
    public int ProcessedDocuments { get; init; }
    public int TotalConversations { get; init; }
    public IReadOnlyList<DocumentListItemViewModel> RecentDocuments { get; init; } = [];
    public IReadOnlyList<ConversationListItemViewModel> RecentConversations { get; init; } = [];
    public OllamaHealthStatus Ollama { get; init; } = OllamaHealthStatus.Unavailable("Status not checked.");
}
