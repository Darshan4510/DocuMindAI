
using DocuMindAI.Web.Data;
using DocuMindAI.Web.Models.Configuration;
using DocuMindAI.Web.Models.Entities;
using DocuMindAI.Web.Services;
using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------
// 1. Storage directories
// ---------------------------------------------------------

var contentRoot = builder.Environment.ContentRootPath;

Directory.CreateDirectory(Path.Combine(contentRoot, "Data"));
Directory.CreateDirectory(Path.Combine(contentRoot, "Storage", "Documents"));
Directory.CreateDirectory(Path.Combine(contentRoot, "Storage", "Temp"));

// ---------------------------------------------------------
// 2. Configuration
// ---------------------------------------------------------

builder.Services
    .AddOptions<OllamaOptions>()
    .Bind(builder.Configuration.GetSection(OllamaOptions.SectionName))
    .Validate(
        options => Uri.TryCreate(
            options.BaseUrl,
            UriKind.Absolute,
            out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp ||
             uri.Scheme == Uri.UriSchemeHttps),
        "Ollama BaseUrl must be a valid HTTP or HTTPS URL.")
    .Validate(
        options => !string.IsNullOrWhiteSpace(options.ChatModel) &&
                   !string.IsNullOrWhiteSpace(options.EmbeddingModel),
        "Ollama model names are required.")
    .Validate(
        options => options.TimeoutSeconds > 0 &&
                   options.EmbeddingDimension > 0,
        "Ollama timeout and embedding dimension must be positive.")
    .ValidateOnStart();

builder.Services
    .AddOptions<RagOptions>()
    .Bind(builder.Configuration.GetSection(RagOptions.SectionName))
    .Validate(
        options => options.UploadLimitBytes > 0 &&
                   options.ChunkTokenEstimate > 0 &&
                   options.ChunkOverlapTokenEstimate >= 0 &&
                   options.ChunkOverlapTokenEstimate < options.ChunkTokenEstimate &&
                   options.TopK > 0 &&
                   options.MinimumRelevance >= 0 &&
                   options.MinimumRelevance <= 1,
        "RAG configuration contains invalid limits or thresholds.")
    .ValidateOnStart();

// Reject oversized multipart bodies before model binding/copying an upload. The
// storage service repeats the limit check as its defense-in-depth boundary.
var configuredUploadLimit = builder.Configuration.GetValue<long?>(
    "Rag:UploadLimitBytes") ?? 15L * 1024 * 1024;

builder.Services.Configure<FormOptions>(options =>
    options.MultipartBodyLengthLimit = configuredUploadLimit);

// ---------------------------------------------------------
// 3. Database
// ---------------------------------------------------------

var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "DefaultConnection is missing from configuration.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));

// ---------------------------------------------------------
// 4. Identity and authentication
// ---------------------------------------------------------

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;

        options.Password.RequiredLength = 10;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireNonAlphanumeric = false;

        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan =
            TimeSpan.FromMinutes(15);

        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";

    // Keep this aligned with the application's actual access-denied route.
    options.AccessDeniedPath = "/Account/Login";

    options.Cookie.Name = ".DocuMindAI.Authentication";
    options.Cookie.HttpOnly = true;
    // HTTPS is mandatory outside development. SameAsRequest keeps local HTTP
    // launch profiles usable without sending a secure cookie over production HTTP.
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;

    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
});

// ---------------------------------------------------------
// 5. HTTP clients - Ollama
// ---------------------------------------------------------

builder.Services.AddHttpClient<OllamaEmbeddingService>(
    (provider, client) =>
    {
        var settings = provider
            .GetRequiredService<IOptions<OllamaOptions>>()
            .Value;

        client.BaseAddress = new Uri(settings.BaseUrl);
        client.Timeout =
            TimeSpan.FromSeconds(settings.TimeoutSeconds);
    });

builder.Services.AddHttpClient<OllamaChatService>(
    (provider, client) =>
    {
        var settings = provider
            .GetRequiredService<IOptions<OllamaOptions>>()
            .Value;

        client.BaseAddress = new Uri(settings.BaseUrl);
        client.Timeout =
            TimeSpan.FromSeconds(settings.TimeoutSeconds);
    });

builder.Services.AddHttpClient<OllamaHealthService>(
    (provider, client) =>
    {
        var settings = provider
            .GetRequiredService<IOptions<OllamaOptions>>()
            .Value;

        client.BaseAddress = new Uri(settings.BaseUrl);
        client.Timeout =
            TimeSpan.FromSeconds(
                Math.Min(settings.TimeoutSeconds, 10));
    });

// ---------------------------------------------------------
// 6. Application services
// ---------------------------------------------------------

builder.Services.AddScoped<DocumentStorageService>();
builder.Services.AddScoped<DocumentExtractionService>();

builder.Services.AddSingleton<TextChunkingService>();
builder.Services.AddSingleton<VectorSimilarityService>();

builder.Services.AddScoped<RetrievalService>();
builder.Services.AddScoped<DocumentProcessingService>();
builder.Services.AddScoped<RagService>();

builder.Services.AddScoped<DatabaseInitializer>();

// ---------------------------------------------------------
// 7. MVC
// ---------------------------------------------------------

builder.Services.AddControllersWithViews();

// ---------------------------------------------------------
// 8. Build application
// ---------------------------------------------------------

var app = builder.Build();

// ---------------------------------------------------------
// 9. HTTP pipeline
// ---------------------------------------------------------

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// ---------------------------------------------------------
// 10. Database initialization
// ---------------------------------------------------------

await using (var scope = app.Services.CreateAsyncScope())
{
    var initializer = scope.ServiceProvider
        .GetRequiredService<DatabaseInitializer>();

    await initializer.InitializeAsync();
}

// ---------------------------------------------------------
// 11. Start application
// ---------------------------------------------------------

app.Run();

public partial class Program;
