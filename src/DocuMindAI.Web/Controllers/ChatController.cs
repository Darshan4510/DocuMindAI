
using System.Security.Claims;
using System.Text.Json;
using DocuMindAI.Web.Data;
using DocuMindAI.Web.Models.Entities;
using DocuMindAI.Web.Services;
using DocuMindAI.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DocuMindAI.Web.Controllers;

[Authorize]
public sealed class ChatController(
    ApplicationDbContext dbContext,
    RagService ragService,
    ILogger<ChatController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        Guid? id,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();

        var conversations = await dbContext.ChatConversations
            .AsNoTracking()
            .Where(conversation => conversation.UserId == userId)
            .OrderByDescending(conversation => conversation.UpdatedAt)
            .Select(conversation => new ConversationListItemViewModel
            {
                Id = conversation.Id,
                Title = conversation.Title,
                UpdatedAt = conversation.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        var availableDocuments = await GetAvailableDocumentsAsync(
            userId,
            cancellationToken);

        var activeId = id ?? conversations.FirstOrDefault()?.Id;

        if (id.HasValue &&
            !conversations.Any(conversation => conversation.Id == id.Value))
        {
            return NotFound();
        }

        if (!activeId.HasValue)
        {
            return View(new ChatViewModel
            {
                Conversations = conversations,
                AvailableDocuments = availableDocuments
            });
        }

        var conversation = await dbContext.ChatConversations
            .AsNoTracking()
            .Include(item => item.Messages)
            .Include(item => item.ConversationDocuments)
            .SingleOrDefaultAsync(
                item => item.Id == activeId.Value &&
                        item.UserId == userId,
                cancellationToken);

        if (conversation is null)
        {
            return NotFound();
        }

        var selectedDocumentIds = conversation.ConversationDocuments
            .Select(item => item.DocumentId)
            .ToList();

        return View(new ChatViewModel
        {
            ActiveConversationId = conversation.Id,
            ActiveConversationTitle = conversation.Title,
            Conversations = conversations,
            AvailableDocuments = availableDocuments,
            UseAllDocuments = conversation.UseAllDocuments,
            SelectedDocumentIds = selectedDocumentIds,
            Messages = conversation.Messages
                .OrderBy(message => message.CreatedAt)
                .Select(message => new ChatMessageViewModel
                {
                    Role = message.Role,
                    Content = message.Content,
                    CreatedAt = message.CreatedAt,
                    Citations = DeserializeCitations(message.CitationJson)
                })
                .ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(
        StartConversationViewModel model,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();

        var selectedIds = model.SelectedDocumentIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        if (!model.UseAllDocuments && selectedIds.Count == 0)
        {
            TempData["Error"] =
                "Select at least one processed document, or choose all documents.";

            return RedirectToAction(nameof(Index));
        }

        if (!model.UseAllDocuments)
        {
            var validDocumentCount = await dbContext.Documents
                .CountAsync(document =>
                    document.UserId == userId &&
                    document.ProcessingStatus == ProcessingStatus.Processed &&
                    selectedIds.Contains(document.Id),
                    cancellationToken);

            if (validDocumentCount != selectedIds.Count)
            {
                TempData["Error"] =
                    "One or more selected documents are unavailable. Please select your processed documents again.";

                return RedirectToAction(nameof(Index));
            }
        }

        var conversation = new ChatConversation
        {
            UserId = userId,
            UseAllDocuments = model.UseAllDocuments
        };

        if (!model.UseAllDocuments)
        {
            foreach (var documentId in selectedIds)
            {
                conversation.ConversationDocuments.Add(
                    new ConversationDocument
                    {
                        ConversationId = conversation.Id,
                        DocumentId = documentId
                    });
            }
        }

        dbContext.ChatConversations.Add(conversation);

        await dbContext.SaveChangesAsync(cancellationToken);

        return RedirectToAction(nameof(Index), new { id = conversation.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(
        ChatInputViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] =
                "Enter a question between 2 and 4,000 characters.";

            return RedirectToAction(nameof(Index), new
            {
                id = model.ConversationId
            });
        }

        var userId = GetUserId();
        ChatConversation conversation;

        if (model.ConversationId.HasValue)
        {
            var existingConversation = await dbContext.ChatConversations
                .Include(item => item.ConversationDocuments)
                .SingleOrDefaultAsync(
                    item => item.Id == model.ConversationId.Value &&
                            item.UserId == userId,
                    cancellationToken);

            if (existingConversation is null)
            {
                return NotFound();
            }

            conversation = existingConversation;
        }
        else
        {
            conversation = new ChatConversation
            {
                UserId = userId,
                UseAllDocuments = true
            };

            dbContext.ChatConversations.Add(conversation);
        }

        var question = model.Question.Trim();

        var isFirstQuestion = !await dbContext.ChatMessages
            .AnyAsync(
                message => message.ConversationId == conversation.Id,
                cancellationToken);

        if (isFirstQuestion)
        {
            conversation.Title = MakeTitle(question);
        }

        conversation.UpdatedAt = DateTimeOffset.UtcNow;

        dbContext.ChatMessages.Add(new ChatMessage
        {
            ConversationId = conversation.Id,
            Role = MessageRole.User,
            Content = question
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            IReadOnlyCollection<Guid>? selectedDocumentIds = null;

            if (!conversation.UseAllDocuments)
            {
                selectedDocumentIds = conversation.ConversationDocuments
                    .Select(item => item.DocumentId)
                    .Distinct()
                    .ToList();

                if (selectedDocumentIds.Count == 0)
                {
                    throw new InvalidOperationException(
                        "This conversation has no selected documents. Start a new conversation and select at least one processed document.");
                }
            }

            var answer = await ragService.AnswerAsync(
                userId,
                question,
                selectedDocumentIds,
                cancellationToken);

            dbContext.ChatMessages.Add(new ChatMessage
            {
                ConversationId = conversation.Id,
                Role = MessageRole.Assistant,
                Content = answer.Content,
                CitationJson = answer.Sources.Count == 0
                    ? null
                    : JsonSerializer.Serialize(
                        answer.Sources.Select(source =>
                            new SourceCitation(
                                source.DocumentId,
                                source.DocumentName,
                                source.PageNumber,
                                source.SectionTitle)))
            });

            conversation.UpdatedAt = DateTimeOffset.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (OllamaServiceException exception)
        {
            logger.LogInformation(
                exception,
                "Chat response unavailable for conversation {ConversationId}.",
                conversation.Id);

            dbContext.ChatMessages.Add(new ChatMessage
            {
                ConversationId = conversation.Id,
                Role = MessageRole.Assistant,
                Content = exception.Message
            });

            await dbContext.SaveChangesAsync(cancellationToken);

            TempData["Error"] = exception.Message;
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(
                exception,
                "Conversation {ConversationId} has an invalid document selection.",
                conversation.Id);

            dbContext.ChatMessages.Add(new ChatMessage
            {
                ConversationId = conversation.Id,
                Role = MessageRole.Assistant,
                Content = exception.Message
            });

            await dbContext.SaveChangesAsync(cancellationToken);

            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Index), new
        {
            id = conversation.Id
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Rename(
        Guid id,
        RenameConversationViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] =
                "Conversation titles must be between 1 and 200 characters.";

            return RedirectToAction(nameof(Index), new { id });
        }

        var conversation = await dbContext.ChatConversations
            .SingleOrDefaultAsync(
                item => item.Id == id && item.UserId == GetUserId(),
                cancellationToken);

        if (conversation is null)
        {
            return NotFound();
        }

        conversation.Title = model.Title.Trim();
        conversation.UpdatedAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        var conversation = await dbContext.ChatConversations
            .SingleOrDefaultAsync(
                item => item.Id == id && item.UserId == GetUserId(),
                cancellationToken);

        if (conversation is null)
        {
            return NotFound();
        }

        dbContext.ChatConversations.Remove(conversation);

        await dbContext.SaveChangesAsync(cancellationToken);

        TempData["Success"] = "Conversation deleted.";

        return RedirectToAction(nameof(Index));
    }

    private async Task<IReadOnlyList<DocumentSelectionItemViewModel>>
        GetAvailableDocumentsAsync(
            string userId,
            CancellationToken cancellationToken)
    {
        return await dbContext.Documents
            .AsNoTracking()
            .Where(document =>
                document.UserId == userId &&
                document.ProcessingStatus == ProcessingStatus.Processed)
            .OrderByDescending(document => document.UploadedAt)
            .Select(document => new DocumentSelectionItemViewModel
            {
                Id = document.Id,
                FileName = document.OriginalFileName,
                UploadedAt = document.UploadedAt,
                TotalChunks = document.TotalChunks
            })
            .ToListAsync(cancellationToken);
    }

    private static string MakeTitle(string question)
    {
        var normalized = string.Join(
            ' ',
            question.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries));

        return normalized.Length <= 60
            ? normalized
            : $"{normalized[..57]}...";
    }

    private static IReadOnlyList<SourceCitation> DeserializeCitations(
        string? sourceJson)
    {
        if (string.IsNullOrWhiteSpace(sourceJson))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<SourceCitation>>(sourceJson) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private string GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    }
}
