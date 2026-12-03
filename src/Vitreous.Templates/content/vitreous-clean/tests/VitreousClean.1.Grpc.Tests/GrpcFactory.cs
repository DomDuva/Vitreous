using Grpc.Net.Client;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using VitreousClean._1.Grpc.Protos;
#if (ServerDatabase)
using VitreousClean._1.Tests;
#endif

namespace VitreousClean._1.Grpc.Tests;

#if (DbSqlite)
/// <summary>Runs the whole app in memory, with a database of its own that is deleted afterwards.</summary>
public sealed class GrpcFactory : WebApplicationFactory<Program>
#else
/// <summary>Runs the whole app in memory, with a database of its own on the <see cref="DatabaseServer"/>.</summary>
public sealed class GrpcFactory(DatabaseServer server) : WebApplicationFactory<Program>
#endif
{
#if (DbSqlite)
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

#endif
    /// <summary>
    /// A client of the generated OrderService. Its channel sends the HTTP/2 calls to the in-memory
    /// server: no port, no network.
    /// </summary>
    public OrderService.OrderServiceClient CreateOrderClient() =>
        new(GrpcChannel.ForAddress(Server.BaseAddress, new GrpcChannelOptions { HttpHandler = Server.CreateHandler() }));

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
