using System.ComponentModel.DataAnnotations;

namespace DocuMindAI.Web.Models.Entities;

public class ChatMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public MessageRole Role { get; set; }
    [Required] public string Content { get; set; } = string.Empty;
    [MaxLength(8000)] public string? CitationJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ChatConversation? Conversation { get; set; }
}
