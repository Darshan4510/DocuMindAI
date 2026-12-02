
using System.ComponentModel.DataAnnotations;

namespace DocuMindAI.Web.Models.Entities;

public class Document
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required, MaxLength(260)]
    public string OriginalFileName { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string StoredFileName { get; set; } = string.Empty;

    [Required, MaxLength(16)]
    public string FileExtension { get; set; } = string.Empty;

    [MaxLength(128)]
    public string ContentType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public ProcessingStatus ProcessingStatus { get; set; }
        = ProcessingStatus.Pending;

    [MaxLength(2000)]
    public string? ProcessingError { get; set; }

    public DateTimeOffset UploadedAt { get; set; }
        = DateTimeOffset.UtcNow;

    public DateTimeOffset? ProcessedAt { get; set; }

    public int TotalChunks { get; set; }

    public ApplicationUser? User { get; set; }

    public ICollection<DocumentChunk> Chunks { get; set; }
        = new List<DocumentChunk>();

    public ICollection<ConversationDocument> ConversationDocuments { get; set; }
        = new List<ConversationDocument>();
}
