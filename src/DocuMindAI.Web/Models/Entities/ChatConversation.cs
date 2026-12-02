
using System.ComponentModel.DataAnnotations;

namespace DocuMindAI.Web.Models.Entities;

public class ChatConversation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Title { get; set; } = "New conversation";

    // Existing conversations use all processed documents by default.
    public bool UseAllDocuments { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ApplicationUser? User { get; set; }

    public ICollection<ChatMessage> Messages { get; set; }
        = new List<ChatMessage>();

    public ICollection<ConversationDocument> ConversationDocuments { get; set; }
        = new List<ConversationDocument>();
}
