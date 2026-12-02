using System.Security.Claims;
using DocuMindAI.Web.Data;
using DocuMindAI.Web.Models.Entities;
using DocuMindAI.Web.Services;
using DocuMindAI.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DocuMindAI.Web.Controllers;

[Authorize]
public sealed class DashboardController(ApplicationDbContext dbContext, OllamaHealthService healthService) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var documents = dbContext.Documents.AsNoTracking().Where(document => document.UserId == userId);
        var conversations = dbContext.ChatConversations.AsNoTracking().Where(conversation => conversation.UserId == userId);
        var model = new DashboardViewModel
        {
            TotalDocuments = await documents.CountAsync(cancellationToken),
            ProcessedDocuments = await documents.CountAsync(document => document.ProcessingStatus == ProcessingStatus.Processed, cancellationToken),
            TotalConversations = await conversations.CountAsync(cancellationToken),
            RecentDocuments = await documents.OrderByDescending(document => document.UploadedAt).Take(5).Select(document => new DocumentListItemViewModel
            {
                Id = document.Id, OriginalFileName = document.OriginalFileName, FileExtension = document.FileExtension, FileSize = document.FileSize,
                ProcessingStatus = document.ProcessingStatus, ProcessingError = document.ProcessingError, UploadedAt = document.UploadedAt, TotalChunks = document.TotalChunks
            }).ToListAsync(cancellationToken),
            RecentConversations = await conversations.OrderByDescending(conversation => conversation.UpdatedAt).Take(5).Select(conversation => new ConversationListItemViewModel
            {
                Id = conversation.Id, Title = conversation.Title, UpdatedAt = conversation.UpdatedAt
            }).ToListAsync(cancellationToken),
            Ollama = await healthService.CheckAsync(cancellationToken)
        };
        return View(model);
    }
}
