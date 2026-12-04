using System.Diagnostics.CodeAnalysis;

namespace Vitreous.Agents;

/// <summary>
/// The agent tools registered with <c>AddVitreousAgentTools</c>, ready to hand to Agent Framework
/// (<c>ChatOptions.Tools</c>) or any other Microsoft.Extensions.AI client.
/// </summary>
/// <remarks>
/// Tools that need approval (see <see cref="VitreousAgentToolOptions.RequireApprovalFor"/>) are
/// <see cref="ApprovalRequiredAIFunction"/> wrappers around a <see cref="VitreousAgentTool"/>.
/// </remarks>
public interface IVitreousAgentTools
{
    /// <summary>Every tool, ordered by name.</summary>
    IReadOnlyList<AIFunction> Tools { get; }

    /// <summary>The descriptors of every tool, ordered by name.</summary>
    IReadOnlyList<VitreousAgentToolDescriptor> Descriptors { get; }

    /// <summary>The tools whose descriptor matches <paramref name="predicate"/>, for example one risk level or tag.</summary>
    IReadOnlyList<AIFunction> GetTools(Func<VitreousAgentToolDescriptor, bool> predicate);

    /// <summary>Finds a tool by name.</summary>
    bool TryGetTool(string name, [NotNullWhen(true)] out AIFunction? tool);

    /// <summary>
    /// The tools for one agent run: every call they make carries <paramref name="runId"/> (and
    /// <paramref name="items"/>) in <see cref="AIFunctionArguments.Context"/>, so per-run budgets,
    /// the audit and telemetry group the calls by run. Tools that need approval stay
    /// <see cref="ApprovalRequiredAIFunction"/>s.
    /// </summary>
    /// <param name="runId">The run id, as <see cref="AgentToolCall.RunId"/>.</param>
    /// <param name="items">More values for <see cref="AgentToolCall.Items"/>, such as the agent name. Values the caller already put in the context win.</param>
    /// <param name="predicate">Which tools to include. Default: all.</param>
    IReadOnlyList<AIFunction> ForRun(
        string runId,
        IReadOnlyDictionary<object, object?>? items = null,
        Func<VitreousAgentToolDescriptor, bool>? predicate = null);

    /// <summary>
    /// Runs a call as a dry run, so an approval screen can show what it would do next to the request.
    /// The handler sees <see cref="AgentToolCall.IsDryRun"/> and must report what it would do
    /// without doing it.
    /// </summary>
    /// <remarks>
    /// Only tools marked <see cref="AgentToolAttribute.SupportsDryRun"/> run; for others this returns
    /// <see langword="null"/>. A preview needs no approval, is not counted against a budget, and is
    /// audited with <see cref="AgentToolAuditEntry.IsDryRun"/> set. With Agent Framework, pass
    /// <c>request.ToolCall as FunctionCallContent</c> from a <see cref="ToolApprovalRequestContent"/>.
    /// </remarks>
    /// <param name="call">The call to preview: the tool name, its arguments and the call id.</param>
    /// <param name="context">
    /// Values for <see cref="AgentToolCall.Items"/>, such as <see cref="AgentToolCall.RunIdKey"/>.
    /// </param>
    /// <param name="cancellationToken">Cancels the preview.</param>
    /// <returns>
    /// The tool output, in the same JSON shape as a real call, or <see langword="null"/> when the
    /// tool does not support a dry run.
    /// </returns>
    /// <exception cref="ArgumentException">No tool has the call's name.</exception>
    ValueTask<JsonElement?> PreviewAsync(
        FunctionCallContent call,
        IDictionary<object, object?>? context = null,
        CancellationToken cancellationToken = default);
}
