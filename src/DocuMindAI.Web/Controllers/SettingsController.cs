using DocuMindAI.Web.Models.Configuration;
using DocuMindAI.Web.Services;
using DocuMindAI.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DocuMindAI.Web.Controllers;

[Authorize]
public sealed class SettingsController(OllamaHealthService healthService, IOptions<OllamaOptions> ollama, IOptions<RagOptions> rag) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var settings = ollama.Value;
        return View(new SettingsViewModel
        {
            ChatModel = settings.ChatModel,
            EmbeddingModel = settings.EmbeddingModel,
            EmbeddingDimension = settings.EmbeddingDimension,
            UploadLimitBytes = rag.Value.UploadLimitBytes,
            Ollama = await healthService.CheckAsync(cancellationToken)
        });
    }
}
