using DocuMindAI.Web.Models.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DocuMindAI.Tests.Integration;

public class DatabasePersistenceTests
{
    [Fact]
    public async Task SQLite_persists_document_chunks_and_conversation_messages_with_relationships()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = TestSupport.CreateSqliteContext(connection);
        var user = new ApplicationUser { Id = "owner", UserName = "owner@example.com", NormalizedUserName = "OWNER@EXAMPLE.COM" };
        var document = new Document { UserId = user.Id, OriginalFileName = "guide.txt", StoredFileName = "guide.txt", FileExtension = ".txt", ProcessingStatus = ProcessingStatus.Processed };
        var conversation = new ChatConversation { UserId = user.Id, Title = "Guide question" };
        db.AddRange(user, document, conversation);
        db.Add(new DocumentChunk { Document = document, ChunkIndex = 0, Content = "A source passage", EmbeddingJson = "[1,0,0]" });
        db.Add(new ChatMessage { Conversation = conversation, Role = MessageRole.User, Content = "What does the guide say?" });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var persistedDocument = await db.Documents.Include(item => item.Chunks).SingleAsync();
        var persistedConversation = await db.ChatConversations.Include(item => item.Messages).SingleAsync();
        Assert.Equal("owner", persistedDocument.UserId);
        Assert.Single(persistedDocument.Chunks);
        Assert.Equal("owner", persistedConversation.UserId);
        Assert.Single(persistedConversation.Messages);
    }
}
