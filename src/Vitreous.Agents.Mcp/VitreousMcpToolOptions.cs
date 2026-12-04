namespace Vitreous.Agents.Mcp;

/// <summary>Options for <see cref="VitreousMcpServerBuilderExtensions.WithVitreousAgentTools"/>.</summary>
public sealed class VitreousMcpToolOptions
{
    /// <summary>How tools that need approval are served. Default: <see cref="McpApprovalMode.Elicit"/>.</summary>
    public McpApprovalMode ApprovalMode { get; set; } = McpApprovalMode.Elicit;

    /// <summary>
    /// Which tools to serve, for example one tag or risk level. Default: every tool in
    /// <see cref="IVitreousAgentTools"/>.
    /// </summary>
    public Func<VitreousAgentToolDescriptor, bool>? Filter { get; set; }
}
