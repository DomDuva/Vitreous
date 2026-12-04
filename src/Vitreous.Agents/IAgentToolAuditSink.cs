namespace Vitreous.Agents;

/// <summary>
/// Receives one <see cref="AgentToolAuditEntry"/> per agent tool call, for example to store it in
/// a database. Register implementations in DI with any lifetime: they are resolved from the call's
/// own DI scope, after the handler has finished.
/// </summary>
/// <remarks>
/// A sink that logs every call (category <c>Vitreous.Agents.Audit</c>, without the arguments) is
/// always registered. An exception thrown by a sink is logged and does not change the tool output.
/// </remarks>
public interface IAgentToolAuditSink
{
    /// <summary>Records one call.</summary>
    /// <param name="entry">What was called, with which arguments, and how it ended.</param>
    /// <param name="cancellationToken">Not the call's token: the entry is written even when the call was canceled.</param>
    ValueTask WriteAsync(AgentToolAuditEntry entry, CancellationToken cancellationToken);
}
