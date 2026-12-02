
namespace DocuMindAI.Web.Models.Entities;

public class ConversationDocument
{
    public Guid ConversationId { get; set; }

    public Guid DocumentId { get; set; }

    public ChatConversation? Conversation { get; set; }

    public Document? Document { get; set; }
}
