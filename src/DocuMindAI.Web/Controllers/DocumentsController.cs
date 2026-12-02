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
public sealed class DocumentsController(
    ApplicationDbContext dbContext,
    DocumentStorageService storage,
    DocumentProcessingService processing,
    ILogger<DocumentsController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var documents = await dbContext.Documents.AsNoTracking().Where(document => document.UserId == userId)
            .OrderByDescending(document => document.UploadedAt)
            .Select(document => new DocumentListItemViewModel
            {
                Id = document.Id, OriginalFileName = document.OriginalFileName, FileExtension = document.FileExtension, FileSize = document.FileSize,
                ProcessingStatus = document.ProcessingStatus, ProcessingError = document.ProcessingError, UploadedAt = document.UploadedAt, TotalChunks = document.TotalChunks
            }).ToListAsync(cancellationToken);
        return View(new DocumentsViewModel { Documents = documents, UploadLimitBytes = storage.UploadLimitBytes });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(15 * 1024 * 1024)]
    public async Task<IActionResult> Upload(IFormFile? file, CancellationToken cancellationToken)
    {
        StoredUpload stored;
        try
        {
            stored = await storage.SaveAsync(file!, cancellationToken);
        }
        catch (FileValidationException exception)
        {
            TempData["Error"] = exception.Message;
            return RedirectToAction(nameof(Index));
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Document upload could not be stored.");
            TempData["Error"] = "The document could not be saved. Please try again.";
            return RedirectToAction(nameof(Index));
        }

        var document = new Document
        {
            UserId = GetUserId(), OriginalFileName = stored.OriginalFileName, StoredFileName = stored.StoredFileName,
            FileExtension = stored.FileExtension, ContentType = stored.ContentType, FileSize = stored.FileSize
        };
        try
        {
            dbContext.Documents.Add(document);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await storage.DeleteAsync(stored.StoredFileName);
            throw;
        }

        var result = await processing.ProcessAsync(document.Id, document.UserId, cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? $"{document.OriginalFileName} was processed and is ready for questions."
            : $"{document.OriginalFileName} was saved, but could not be processed: {result.Error}";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Retry(Guid id, CancellationToken cancellationToken)
    {
        var document = await dbContext.Documents.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && item.UserId == GetUserId(), cancellationToken);
        if (document is null) return NotFound();
        var result = await processing.ProcessAsync(id, GetUserId(), cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "Document processing completed." : result.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var document = await dbContext.Documents.SingleOrDefaultAsync(item => item.Id == id && item.UserId == GetUserId(), cancellationToken);
        if (document is null) return NotFound();
        dbContext.Documents.Remove(document);
        await dbContext.SaveChangesAsync(cancellationToken);
        await storage.DeleteAsync(document.StoredFileName);
        TempData["Success"] = "Document deleted.";
        return RedirectToAction(nameof(Index));
    }

    private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
