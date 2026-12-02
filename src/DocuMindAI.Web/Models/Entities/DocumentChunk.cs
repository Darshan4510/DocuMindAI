using System.ComponentModel.DataAnnotations;

namespace DocuMindAI.Web.Models.Entities;

public class DocumentChunk
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public int ChunkIndex { get; set; }
    [Required] public string Content { get; set; } = string.Empty;
    public int? PageNumber { get; set; }
    [MaxLength(500)] public string? SectionTitle { get; set; }
    [Required] public string EmbeddingJson { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Document? Document { get; set; }
}
