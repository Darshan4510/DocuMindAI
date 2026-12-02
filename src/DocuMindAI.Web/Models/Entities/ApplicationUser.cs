using Microsoft.AspNetCore.Identity;

namespace DocuMindAI.Web.Models.Entities;

public class ApplicationUser : IdentityUser
{
    public ICollection<Document> Documents { get; set; } = new List<Document>();
    public ICollection<ChatConversation> Conversations { get; set; } = new List<ChatConversation>();
}
