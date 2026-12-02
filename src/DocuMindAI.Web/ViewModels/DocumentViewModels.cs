using DocuMindAI.Web.Models.Entities;

namespace DocuMindAI.Web.ViewModels;

public sealed class DocumentsViewModel
{
    public IReadOnlyList<DocumentListItemViewModel> Documents { get; init; } = [];
    public long UploadLimitBytes { get; init; }
}

public sealed class DocumentListItemViewModel
{
    public Guid Id { get; init; }
    public string OriginalFileName { get; init; } = string.Empty;
    public string FileExtension { get; init; } = string.Empty;
    public long FileSize { get; init; }
    public ProcessingStatus ProcessingStatus { get; init; }
    public string? ProcessingError { get; init; }
    public DateTimeOffset UploadedAt { get; init; }
    public int TotalChunks { get; init; }
}
