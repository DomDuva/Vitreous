using Grpc.Net.Client;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using VitreousClean._1.Grpc.Protos;

namespace VitreousClean._1.Grpc.Tests;

/// <summary>Runs the whole app in memory, with a database of its own that is deleted afterwards.</summary>
public sealed class GrpcFactory : WebApplicationFactory<Program>
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    /// <summary>
    /// A client of the generated OrderService. Its channel sends the HTTP/2 calls to the in-memory
    /// server: no port, no network.
    /// </summary>
    public OrderService.OrderServiceClient CreateOrderClient() =>
        new(GrpcChannel.ForAddress(Server.BaseAddress, new GrpcChannelOptions { HttpHandler = Server.CreateHandler() }));

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting(
            "ConnectionStrings:Database",
            $"Data Source={Path.Combine(_directory.FullName, "test.db")};Pooling=False");

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        _directory.Delete(recursive: true);
    }
}
