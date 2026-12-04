namespace Vitreous.Agents.Mcp;

/// <summary>
/// How tools that need approval (<see cref="VitreousAgentToolDescriptor.RequiresApproval"/>) are
/// served over MCP, which has no approval round trip like Agent Framework's.
/// </summary>
public enum McpApprovalMode
{
    /// <summary>
    /// Ask the user through MCP elicitation before each call, with the dry-run preview when the tool
    /// has one. When the client cannot elicit (it does not support it, or the session is stateless),
    /// the call is refused with an <c>APPROVAL_REQUIRED</c> error. The default.
    /// </summary>
    Elicit = 0,

    /// <summary>Do not serve tools that need approval.</summary>
    Exclude = 1,

    /// <summary>
    /// Serve them and rely on the client to confirm each call with the user, as most coding agents
    /// do. The risk level is in the tool annotations (<c>readOnlyHint</c>, <c>destructiveHint</c>).
    /// A warning is logged when destructive tools are served this way.
    /// </summary>
    TrustClient = 2,
}
