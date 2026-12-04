
using System.Security.Claims;
using DocuMindAI.Web.Controllers;
using DocuMindAI.Web.Data;
using DocuMindAI.Web.Models.Entities;
using DocuMindAI.Web.Services;
using DocuMindAI.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DocuMindAI.Tests.Controllers;

public class OwnershipControllerTests
{
    [Fact]
    public async Task Chat_controller_returns_not_found_for_another_users_conversation()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = TestSupport.CreateSqliteContext(connection);

        var one = new ApplicationUser
        {
            Id = "user-one",
            UserName = "one@example.com",
            NormalizedUserName = "ONE@EXAMPLE.COM"
        };

        var two = new ApplicationUser
        {
            Id = "user-two",
            UserName = "two@example.com",
            NormalizedUserName = "TWO@EXAMPLE.COM"
        };

        var privateConversation = new ChatConversation
        {
            UserId = two.Id,
            Title = "Private"
        };

        db.AddRange(one, two, privateConversation);
        await db.SaveChangesAsync();

        var controller = new ChatController(
            db,
            CreateRag(db),
            TestSupport.Logger<ChatController>());

        SetUser(controller, one.Id);

        var result = await controller.Index(
            privateConversation.Id,
            CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Chat_send_handles_conversation_with_deleted_document_selection()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = TestSupport.CreateSqliteContext(connection);

        var user = new ApplicationUser
        {
            Id = "user-one",
            UserName = "one@example.com",
            NormalizedUserName = "ONE@EXAMPLE.COM"
        };

        var conversation = new ChatConversation
        {
            UserId = user.Id,
            Title = "Old document conversation",
            UseAllDocuments = false
        };

        db.AddRange(user, conversation);
        await db.SaveChangesAsync();

        var controller = new ChatController(
            db,
            CreateRag(db),
            TestSupport.Logger<ChatController>());

        SetUser(controller, user.Id);

        var result = await controller.Send(
            new ChatInputViewModel
            {
                ConversationId = conversation.Id,
                Question = "What does the document say?"
            },
            CancellationToken.None);

        Assert.IsType<RedirectToActionResult>(result);

        var messages = await db.ChatMessages
            .Where(message => message.ConversationId == conversation.Id)
            .ToListAsync();

        Assert.Equal(2, messages.Count);
        Assert.Contains(messages, message => message.Role == MessageRole.User);

        var assistantMessage = Assert.Single(
            messages,
            message => message.Role == MessageRole.Assistant);

        Assert.Contains("no longer available", assistantMessage.Content);
    }

    [Fact]
    public async Task Documents_controller_does_not_delete_another_users_document()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = TestSupport.CreateSqliteContext(connection);

        var one = new ApplicationUser
        {
            Id = "user-one",
            UserName = "one@example.com",
            NormalizedUserName = "ONE@EXAMPLE.COM"
        };

        var two = new ApplicationUser
        {
            Id = "user-two",
            UserName = "two@example.com",
            NormalizedUserName = "TWO@EXAMPLE.COM"
        };

        var document = new Document
        {
            UserId = two.Id,
            OriginalFileName = "private.txt",
            StoredFileName = "private.txt",
            FileExtension = ".txt"
        };

        db.AddRange(one, two, document);
        await db.SaveChangesAsync();

        var root = Path.Combine(
            Path.GetTempPath(),
            $"documind-test-{Guid.NewGuid():N}");

        Directory.CreateDirectory(root);

        try
        {
            var storage = new DocumentStorageService(
                new TestWebHostEnvironment(root),
                TestSupport.Rag(),
                TestSupport.Logger<DocumentStorageService>());

            var processing = new DocumentProcessingService(
                db,
                storage,
                new DocumentExtractionService(
                    TestSupport.Logger<DocumentExtractionService>()),
                new TextChunkingService(TestSupport.Rag()),
                CreateEmbeddings(),
                TestSupport.Logger<DocumentProcessingService>());

            var controller = new DocumentsController(
                db,
                storage,
                processing,
                TestSupport.Logger<DocumentsController>());

            SetUser(controller, one.Id);

            var result = await controller.Delete(
                document.Id,
                CancellationToken.None);

            Assert.IsType<NotFoundResult>(result);
            Assert.NotNull(await db.Documents.FindAsync(document.Id));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void SetUser(Controller controller, string userId) =>
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(
                    new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, userId)],
                        "test"))
            }
        };

    private static OllamaEmbeddingService CreateEmbeddings() =>
        new(
            TestSupport.Client(
                _ => Responses.Json("{\"embeddings\":[[1,0,0]]}")),
            TestSupport.Ollama(),
            TestSupport.Logger<OllamaEmbeddingService>());

    private static RagService CreateRag(ApplicationDbContext db) =>
        new(
            CreateEmbeddings(),
            new RetrievalService(
                db,
                new VectorSimilarityService(),
                TestSupport.Rag(),
                TestSupport.Logger<RetrievalService>()),
            new OllamaChatService(
                TestSupport.Client(
                    _ => Responses.Json("{\"message\":{\"content\":\"unused\"}}")),
                TestSupport.Ollama(),
                TestSupport.Logger<OllamaChatService>()));
}
