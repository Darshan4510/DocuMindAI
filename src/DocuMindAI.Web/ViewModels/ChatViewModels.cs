
using System.ComponentModel.DataAnnotations;
using DocuMindAI.Web.Models.Entities;

namespace DocuMindAI.Web.ViewModels;

public sealed class ChatViewModel
{
    public Guid? ActiveConversationId { get; init; }

    public string ActiveConversationTitle { get; init; } = "New conversation";

    public IReadOnlyList<ConversationListItemViewModel> Conversations { get; init; } = [];

    public IReadOnlyList<ChatMessageViewModel> Messages { get; init; } = [];

    public IReadOnlyList<DocumentSelectionItemViewModel> AvailableDocuments { get; init; } = [];

    public IReadOnlyList<Guid> SelectedDocumentIds { get; init; } = [];

    public bool UseAllDocuments { get; init; } = true;
}

public sealed class ConversationListItemViewModel
{
    public Guid Id { get; init; }

    public string Title { get; init; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed class DocumentSelectionItemViewModel
{
    public Guid Id { get; init; }

    public string FileName { get; init; } = string.Empty;

    public DateTimeOffset UploadedAt { get; init; }

    public int TotalChunks { get; init; }
}

public sealed class StartConversationViewModel
{
    public bool UseAllDocuments { get; set; } = true;

    public List<Guid> SelectedDocumentIds { get; set; } = [];
}

public sealed class ChatMessageViewModel
{
    public MessageRole Role { get; init; }

    public string Content { get; init; } = string.Empty;

    public DateTimeOffset CreatedAt { get; init; }

    public IReadOnlyList<SourceCitation> Citations { get; init; } = [];
}

public sealed class ChatInputViewModel
{
    [Required, StringLength(4000, MinimumLength = 2)]
    public string Question { get; set; } = string.Empty;

    public Guid? ConversationId { get; set; }
}

public sealed class RenameConversationViewModel
{
    [Required, StringLength(200, MinimumLength = 1)]
    public string Title { get; set; } = string.Empty;
}

public sealed record SourceCitation(
    Guid DocumentId,
    string DocumentName,
    int? PageNumber,
    string? SectionTitle)
{
    public string Label => PageNumber.HasValue
        ? $"{DocumentName} · page {PageNumber}"
        : !string.IsNullOrWhiteSpace(SectionTitle)
            ? $"{DocumentName} · {SectionTitle}"
            : DocumentName;
}
