using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
#if (ServerDatabase)
using VitreousClean._1.Tests;
#endif

namespace VitreousClean._1.Blazor.Tests;

#if (DbSqlite)
/// <summary>Runs the whole app in memory, with a database of its own that is deleted afterwards.</summary>
public sealed class WebFactory : WebApplicationFactory<Program>
#else
/// <summary>Runs the whole app in memory, with a database of its own on the <see cref="DatabaseServer"/>.</summary>
public sealed class WebFactory(DatabaseServer server) : WebApplicationFactory<Program>
#endif
{
#if (DbSqlite)
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

#endif
#if (DbSqlite)
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting(
            "ConnectionStrings:Database",
            $"Data Source={Path.Combine(_directory.FullName, "test.db")};Pooling=False");

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        _directory.Delete(recursive: true);
    }
#else
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Database", server.NewDatabase());
#endif
}
