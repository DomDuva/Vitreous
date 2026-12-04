using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vitreous.Agents.Mcp;

namespace VitreousAgent._1.Agent;

/// <summary>
/// Serves the app's agent tools over MCP on stdin/stdout, for MCP clients such as Claude Code, VS Code
/// or Cursor. Tools that need approval ask the user through MCP elicitation; a client that can't
/// ask gets an APPROVAL_REQUIRED error instead.
/// </summary>
public static class McpServer
{
    public static async Task RunAsync(CancellationToken cancellationToken)
    {
        var builder = Program.CreateBuilder();   // logs already go to stderr: stdout is the protocol
        builder.Services.AddMcpServer()
            .WithStdioServerTransport()
            .WithVitreousAgentTools();

        await builder.Build().RunAsync(cancellationToken);
    }
}
