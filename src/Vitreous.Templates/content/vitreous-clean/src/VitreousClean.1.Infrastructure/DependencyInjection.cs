using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
#if (caching == "memory")
using Vitreous.Caching;
#elif (caching == "redis")
using Vitreous.Caching.Redis;
#endif
using VitreousClean._1.Application.Abstractions;
using VitreousClean._1.Infrastructure.Email;
using VitreousClean._1.Infrastructure.Persistence;

namespace VitreousClean._1.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the implementation of everything Application declares in its Abstractions.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
#if (DbSqlite)
        services.AddDbContext<AppDbContext>(o => o.UseSqlite(DatabaseConnectionString(configuration)));
#elif (DbPostgres)
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(DatabaseConnectionString(configuration)));
#elif (DbSqlServer)
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(DatabaseConnectionString(configuration)));
#elif (DbMySql)
        services.AddDbContext<AppDbContext>(o => o.UseMySQL(DatabaseConnectionString(configuration)));
#endif
        services.AddScoped<IAppDbContext>(static sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IEmailSender, LogEmailSender>();
#if (caching == "memory")

        // Caches the result of every ICacheableQuery. The in-memory IDistributedCache suits one instance;
        // switch to Vitreous.Caching.Redis when you run several.
        services.AddDistributedMemoryCache();
        services.AddVitreousCaching();
#elif (caching == "redis")

        // Caches the result of every ICacheableQuery in Redis (compose.yaml runs one locally). If Redis is
        // down, queries still run: cache errors count as misses.
        services.AddVitreousRedisCaching(o => o.ConnectionString = configuration.GetConnectionString("Redis"));
#endif

        return services;
    }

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
                .CreateLogger(typeof(DependencyInjection))
                .LogWarning(
                    "The project has no EF Core migrations yet, so the database was created from the model. " +
                    "Before the model changes, drop it and add the first migration: " +
                    "dotnet ef database drop, then dotnet ef migrations add InitialCreate (see the README).");
        }
    }

    // Read each time a DbContext is configured, not when the services are registered: the console app
    // and the tests set it after AddInfrastructure.
    private static string DatabaseConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString("Database")
#if (DbSqlite)
        ?? throw new InvalidOperationException("ConnectionStrings:Database is not set. appsettings.json has one.");
#else
        ?? throw new InvalidOperationException(
            "ConnectionStrings:Database is not set. In Development, appsettings.Development.json has one.");
#endif
}
