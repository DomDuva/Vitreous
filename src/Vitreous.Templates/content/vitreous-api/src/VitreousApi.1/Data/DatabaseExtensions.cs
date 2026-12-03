using Microsoft.EntityFrameworkCore;

namespace VitreousApi._1.Data;

public static class DatabaseExtensions
{
    /// <summary>
    /// Brings the database up to date by applying the migrations that haven't run yet. A new project
    /// has none: until you add the first one, the database is created from the model instead
    /// (EnsureCreated), and that database can't be migrated later. Drop it before you add the first
    /// migration (see the README).
    /// </summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;

        if (database.GetMigrations().Any())
        {
            await database.MigrateAsync(ct);
        }
        else if (await database.EnsureCreatedAsync(ct))
        {
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
                .CreateLogger(typeof(DatabaseExtensions))
                .LogWarning(
                    "The project has no EF Core migrations yet, so the database was created from the model. " +
                    "Before the model changes, drop it and add the first migration: " +
                    "dotnet ef database drop, then dotnet ef migrations add InitialCreate (see the README).");
        }
    }

    /// <summary>The connection string of the database. Read when a DbContext is configured, so the tests can replace it.</summary>
    public static string DatabaseConnectionString(this IConfiguration configuration) =>
        configuration.GetConnectionString("Database")
#if (DbSqlite)
        ?? throw new InvalidOperationException("ConnectionStrings:Database is not set. appsettings.json has one.");
#else
        ?? throw new InvalidOperationException(
            "ConnectionStrings:Database is not set. In Development, appsettings.Development.json has one.");
#endif
}
