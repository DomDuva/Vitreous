// DocFX compiles with a Roslyn that reports [Experimental] (Vitreous.Agents) as obsolete (CS0612).
#pragma warning disable CS0612
using Vitreous.Agents;

namespace Vitreous.DevUI.Tracing;

/// <summary>
/// Adds a trace for agent tool calls whose handler never ran (arguments that did not fit, or a
/// call over its budget), so the Agent view shows every call the model made. Calls that ran are
/// traced by <see cref="TracingBehavior{TMessage, TResult}"/>.
/// </summary>
internal sealed class AgentToolTraceSink(TraceStore store, DevUIState state) : IAgentToolAuditSink
{
    public ValueTask WriteAsync(AgentToolAuditEntry entry, CancellationToken cancellationToken)
    {
        if (!state.IsActive || entry.Outcome is not (AgentToolOutcome.InvalidArguments or AgentToolOutcome.BudgetExceeded))
            return default;

        var tool = entry.Tool;
        store.Append(new ExecutionTrace
        {
            Timestamp           = entry.StartedAt,
            MessageType         = tool.RequestType.Name,
            MessageTypeFullName = tool.RequestType.FullName ?? tool.RequestType.Name,
            Category            = tool.Kind == AgentToolKind.Query ? MessageCategory.Query : MessageCategory.Command,
            HandlerType         = "(not run)",
            Duration            = entry.Duration,
            IsSuccess           = false,
            Error               = new ErrorSnapshot(
                entry.ErrorCode ?? "VALIDATION",
                entry.Outcome == AgentToolOutcome.BudgetExceeded
                    ? "The call was over its budget, so the handler did not run."
                    : "The arguments did not fit the message, so the handler did not run."),
            SerializedInput     = entry.Arguments.GetRawText(),   // [Sensitive] values are masked
            CorrelationId       = System.Diagnostics.Activity.Current?.TraceId.ToString(),
            AgentTool           = AgentToolTrace.From(tool, entry.CallId, entry.RunId, entry.IsDryRun),
        });

        return default;
    }
}
