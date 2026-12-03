using System.Data.Common;
#if (DbPostgres)
using Testcontainers.PostgreSql;
#elif (DbSqlServer)
using Testcontainers.MsSql;
#elif (DbMySql)
using Testcontainers.MySql;
#endif

[assembly: AssemblyFixture(typeof(VitreousClean._1.Tests.DatabaseServer))]

namespace VitreousClean._1.Tests;

/// <summary>
/// The database server of a test run: a container that Testcontainers starts before the first test
/// and removes after the last one, so Docker must be running. It is the image compose.yaml runs.
/// Each test class, or test, asks for a database of its own, so tests that run in parallel share no data.
/// The test projects that need it compile this file in (see their .csproj).
/// </summary>
public sealed class DatabaseServer : IAsyncLifetime
{
#if (DbPostgres)
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();
#elif (DbSqlServer)
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
#elif (DbMySql)
    // As root, because each test class creates a database.
    private readonly MySqlContainer _container = new MySqlBuilder("mysql:8.4").WithUsername("root").Build();
#endif

    /// <summary>The connection string of a database that doesn't exist yet: EF Core creates it.</summary>
    public string NewDatabase()
    {
        var connectionString = new DbConnectionStringBuilder { ConnectionString = _container.GetConnectionString() };
        connectionString["Database"] = $"test_{Guid.NewGuid():N}";

        return connectionString.ConnectionString;
    }

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
