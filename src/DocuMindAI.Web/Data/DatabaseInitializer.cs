using Microsoft.EntityFrameworkCore;

namespace DocuMindAI.Web.Data;

public sealed class DatabaseInitializer(ApplicationDbContext dbContext, ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await dbContext.Database.MigrateAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogCritical(exception, "Unable to initialize the DocuMind AI database.");
            throw;
        }
    }
}
