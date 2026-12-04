using DocuMindAI.Web.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DocuMindAI.Tests.Integration;

public class MigrationApplicationTests
{
    [Fact]
    public async Task Database_initializer_applies_the_current_migration_chain_to_a_fresh_sqlite_database()
    {
        var path = Path.Combine(Path.GetTempPath(), $"documind-migration-{Guid.NewGuid():N}.db");
        try
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={path};Pooling=False")
                .Options;
            await using (var db = new ApplicationDbContext(options))
            {
                var initializer = new DatabaseInitializer(
                    db,
                    TestSupport.Logger<DatabaseInitializer>());

                await initializer.InitializeAsync();

                var migrations = await db.Database.GetAppliedMigrationsAsync();
                Assert.Contains(migrations, migration => migration.EndsWith("InitialCreate", StringComparison.Ordinal));
                Assert.Contains(migrations, migration => migration.EndsWith("AddConversationDocumentSelection", StringComparison.Ordinal));
                Assert.True(await db.Database.CanConnectAsync());
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists($"{path}-shm")) File.Delete($"{path}-shm");
            if (File.Exists($"{path}-wal")) File.Delete($"{path}-wal");
        }
    }
}
