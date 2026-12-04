using System.Reflection;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vitreous;
using Vitreous.Agents;
using VitreousAgent._1.Agent;
using VitreousAgent._1.Features.Todos;

// Ctrl+C cancels the token the chat and every tool call receive.
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};
#if (UseMcp)

// 'dotnet run -- mcp' serves the same tools to an MCP client (Claude Code, VS Code, Cursor...).
if (args is ["mcp"])
{
    await McpServer.RunAsync(cancellation.Token);
    return 0;
}
#endif

using var host = CreateBuilder().Build();

try
{
    await host.Services.GetRequiredService<AgentChat>().RunAsync(Console.In, Console.Out, cancellation.Token);
    return 0;
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    return 130;
}

public partial class Program
{
    /// <summary>The app's services. The tests build their host from here too.</summary>
    public static HostApplicationBuilder CreateBuilder()
    {
        // The content root is where appsettings.json is copied, so the app runs from any directory.
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Configuration.AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true);

        // Logs go to stderr, so they never mix with the chat (or, in MCP mode, with the protocol).
        builder.Logging.AddConsole(static o => o.LogToStandardErrorThreshold = LogLevel.Trace);

        // Generated at build time by Vitreous.SourceGeneration: registers every handler, and every
        // message marked [AgentTool] as an agent tool.
        builder.Services.AddVitreousHandlers();

        builder.Services.AddVitreousAgentTools(options =>
        {
            // A model stuck in a loop gets a BUDGET_EXCEEDED error instead of calling a tool again
            // and again. Write and destructive tools need approval (the default).
            options.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 20 };
        });

        builder.Services.AddSingleton<TodoStore>();

        // Created on first use, so the tests (and MCP mode) never need a model or an API key.
        builder.Services.AddSingleton<IChatClient>(sp => ModelClient.Create(sp.GetRequiredService<IConfiguration>()));
        builder.Services.AddSingleton<AgentChat>();

        return builder;
    }
}
