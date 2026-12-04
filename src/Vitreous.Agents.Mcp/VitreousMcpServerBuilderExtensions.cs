using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Vitreous.Agents.Mcp.Internal;

namespace Vitreous.Agents.Mcp;

/// <summary>Serves Vitreous agent tools from an MCP server.</summary>
public static class VitreousMcpServerBuilderExtensions
{
    /// <summary>
    /// Serves every tool in <see cref="IVitreousAgentTools"/> as an MCP server tool: the same name,
    /// description and argument schema, the risk level as tool annotations, and the same JSON output.
    /// Each call goes through the agent tool, so budgets, the audit and telemetry apply. The MCP
    /// session id is the run id (<see cref="AgentToolCall.RunIdKey"/>), or a generated id per session when
    /// the transport has none (stdio), and the request id is the call id.
    /// </summary>
    /// <remarks>
    /// Register the tools with <c>AddVitreousAgentTools</c> as usual. MCP has no approval round
    /// trip like Agent Framework's, so <see cref="VitreousMcpToolOptions.ApprovalMode"/> decides what
    /// happens to tools that need approval: by default the user is asked through elicitation.
    /// </remarks>
    /// <example>
    /// <code>
    /// builder.Services.AddVitreousHandlers();
    /// builder.Services.AddVitreousAgentTools();
    /// builder.Services.AddMcpServer().WithStdioServerTransport().WithVitreousAgentTools();
    /// </code>
    /// </example>
    public static IMcpServerBuilder WithVitreousAgentTools(
        this IMcpServerBuilder builder,
        Action<VitreousMcpToolOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var options = new VitreousMcpToolOptions();
        configure?.Invoke(options);

        builder.Services.AddSingleton<IConfigureOptions<McpServerOptions>>(sp => new ConfigureOptions<McpServerOptions>(server =>
        {
            var tools  = sp.GetRequiredService<IVitreousAgentTools>();
            var logger = (sp.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance).CreateLogger("Vitreous.Agents.Mcp");
            var collection = server.ToolCollection ??= [];

            var trusted = new List<string>();
            foreach (var function in tools.Tools)
            {
                var tool = function.GetService<VitreousAgentTool>()!;
                var descriptor = tool.Descriptor;

                if (options.Filter is { } filter && !filter(descriptor))
                    continue;

                if (descriptor.RequiresApproval)
                {
                    if (options.ApprovalMode == McpApprovalMode.Exclude)
                        continue;
                    if (options.ApprovalMode == McpApprovalMode.TrustClient && descriptor.Risk == ToolRisk.Destructive)
                        trusted.Add(descriptor.Name);
                }

                collection.Add(new VitreousMcpServerTool(tool, tools, options.ApprovalMode));
            }

            if (trusted.Count > 0)
                McpLog.TrustedDestructive(logger, string.Join(", ", trusted));
        }));

        return builder;
    }
}
