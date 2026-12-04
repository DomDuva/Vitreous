namespace Vitreous.Agents;

/// <summary>
/// The agent tool call in progress. <see cref="Current"/> is set while a handler runs because an
/// agent called its tool, and is <see langword="null"/> otherwise, so the same handler can tell
/// an agent call from an HTTP request or any other send.
/// </summary>
public sealed class AgentToolCall
{
    /// <summary>
    /// The key in <see cref="AIFunctionArguments.Context"/> under which a host can pass the
    /// model's function call id. It becomes <see cref="CallId"/>.
    /// </summary>
    public const string CallIdKey = "vitreous.callId";

    /// <summary>
    /// The key in <see cref="AIFunctionArguments.Context"/> under which a host can pass the id of
    /// the agent run. It becomes <see cref="RunId"/>, and per-run budgets
    /// (<see cref="AgentToolBudget.MaxCallsPerRun"/>) count calls by it.
    /// </summary>
    public const string RunIdKey = "vitreous.runId";

    private static readonly AsyncLocal<AgentToolCall?> _current = new();

    internal AgentToolCall(
        VitreousAgentToolDescriptor tool,
        string? callId,
        bool isDryRun,
        IReadOnlyDictionary<object, object?> items)
    {
        Tool     = tool;
        CallId   = callId;
        RunId    = items.TryGetValue(RunIdKey, out var runId) ? runId as string : null;
        IsDryRun = isDryRun;
        Items    = items;
    }

    /// <summary>
    /// The call in progress on this async flow, or <see langword="null"/> outside an agent tool call.
    /// </summary>
    public static AgentToolCall? Current
    {
        get => _current.Value;
        internal set => _current.Value = value;
    }

    /// <summary>The tool being called.</summary>
    public VitreousAgentToolDescriptor Tool { get; }

    /// <summary>
    /// The model's function call id, when the host passed it in
    /// <see cref="AIFunctionArguments.Context"/> under <see cref="CallIdKey"/>.
    /// </summary>
    public string? CallId { get; }

    /// <summary>
    /// The id of the agent run, when the host passed it in <see cref="AIFunctionArguments.Context"/>
    /// under <see cref="RunIdKey"/>.
    /// </summary>
    public string? RunId { get; }

    /// <summary>
    /// Whether the handler should report what it would do without doing it. Only set by
    /// <see cref="IVitreousAgentTools.PreviewAsync"/>, which only runs tools with
    /// <see cref="AgentToolAttribute.SupportsDryRun"/>.
    /// </summary>
    public bool IsDryRun { get; }

    /// <summary>
    /// Values the host passed in <see cref="AIFunctionArguments.Context"/>, such as a run id or
    /// the agent name. Empty when it passed none.
    /// </summary>
    public IReadOnlyDictionary<object, object?> Items { get; }
}
