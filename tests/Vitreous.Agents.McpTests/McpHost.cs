using System.IO.Pipelines;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Server;

namespace Vitreous.Agents.McpTests;

/// <summary>An MCP server with the Vitreous tools and a client, connected over in-memory pipes.</summary>
internal sealed class McpHost : IAsyncDisposable
{
    private readonly ServiceProvider _provider;
    private readonly CancellationTokenSource _stop;
    private readonly Task _server;

    private McpHost(ServiceProvider provider, McpClient client, Task server, CancellationTokenSource stop)
    {
        _provider = provider;
        Client    = client;
        _server   = server;
        _stop     = stop;
    }

    public McpClient Client { get; }

    public List<ElicitRequestParams> Elicitations { get; } = [];

    public Warehouse Warehouse => _provider.GetRequiredService<Warehouse>();

    public static async Task<McpHost> StartAsync(
        Action<VitreousMcpToolOptions>? configure = null,
        Func<ElicitRequestParams, ElicitResult>? elicit = null,
        ILoggerFactory? logs = null,
        Action<VitreousAgentToolOptions>? configureTools = null)
    {
        Pipe clientToServer = new(), serverToClient = new();

        var services = new ServiceCollection();
        services.AddSingleton<Warehouse>();
        services.AddSingleton(logs ?? NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddVitreousHandlers();
        services.AddVitreousAgentTools(configureTools ?? (_ => { }));
        services.AddMcpServer()
            .WithStreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream())
            .WithVitreousAgentTools(configure);

        var provider = services.BuildServiceProvider();
        var host = (McpHost?)null;
        var stop = new CancellationTokenSource();
        var server = provider.GetRequiredService<McpServer>().RunAsync(stop.Token);

        var options = new McpClientOptions();
        if (elicit is not null)
        {
            options.Capabilities = new ClientCapabilities { Elicitation = new ElicitationCapability { Form = new FormElicitationCapability() } };
            options.Handlers = new McpClientHandlers
            {
                ElicitationHandler = (request, _) =>
                {
                    host!.Elicitations.Add(request!);
                    return ValueTask.FromResult(elicit(request!));
                },
            };
        }

        var client = await McpClient.CreateAsync(
            new StreamClientTransport(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream()), options);

        host = new McpHost(provider, client, server, stop);
        return host;
    }

    public async Task<(JsonElement Output, bool IsError)> CallAsync(string tool, object arguments)
    {
        var args = JsonSerializer.SerializeToElement(arguments).EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone());
        var result = await Client.CallToolAsync(tool, args);
        var text = result.Content.OfType<TextContentBlock>().Single().Text;
        return (JsonDocument.Parse(text).RootElement.Clone(), result.IsError == true);
    }

    public static ElicitResult Answer(bool approve, string action = "accept") => new()
    {
        Action  = action,
        Content = new Dictionary<string, JsonElement> { ["approve"] = JsonSerializer.SerializeToElement(approve) },
    };

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync();
        await _stop.CancelAsync();
        try { await _server; } catch (OperationCanceledException) { }
        await _provider.DisposeAsync();
    }
}
