using Vitreous.Agents.Internal;

namespace Vitreous.Agents;

/// <summary>
/// One agent tool call, as written to every <see cref="IAgentToolAuditSink"/>: the tool, the
/// arguments with <see cref="SensitiveAttribute"/> values masked, and how the call ended.
/// </summary>
public sealed class AgentToolAuditEntry
{
    private readonly ReadOnlyMemory<byte> _argumentsJson;
    private readonly SensitiveArguments _sensitive;
    private JsonElement? _arguments;

    internal AgentToolAuditEntry(
        AgentToolCall call,
        ReadOnlyMemory<byte> argumentsJson,
        SensitiveArguments sensitive,
        AgentToolOutcome outcome,
        string? errorCode,
        DateTimeOffset startedAt,
        TimeSpan duration,
        bool isCacheHit)
    {
        _argumentsJson = argumentsJson;
        _sensitive     = sensitive;
        Tool           = call.Tool;
        CallId         = call.CallId;
        RunId          = call.RunId;
        Items          = call.Items;
        IsDryRun       = call.IsDryRun;
        Outcome        = outcome;
        ErrorCode      = errorCode;
        StartedAt      = startedAt;
        Duration       = duration;
        IsCacheHit     = isCacheHit;
    }

    /// <summary>The tool that was called, with its risk level and whether it needs approval.</summary>
    public VitreousAgentToolDescriptor Tool { get; }

    /// <summary>The model's function call id, when the host passed it (<see cref="AgentToolCall.CallIdKey"/>).</summary>
    public string? CallId { get; }

    /// <summary>The agent run id, when the host passed it (<see cref="AgentToolCall.RunIdKey"/>).</summary>
    public string? RunId { get; }

    /// <summary>
    /// The values the host passed in <see cref="AIFunctionArguments.Context"/>, such as the agent
    /// name or who approved the call.
    /// </summary>
    public IReadOnlyDictionary<object, object?> Items { get; }

    /// <summary>
    /// The arguments as the model sent them, as a JSON object. The value of every property marked
    /// <see cref="SensitiveAttribute"/>, also in nested objects and arrays, is replaced by
    /// <c>"***"</c>. An empty object when the host passed no arguments.
    /// </summary>
    public JsonElement Arguments => _arguments ??= _sensitive.Mask(_argumentsJson);

    /// <summary>Whether this was a dry run (<see cref="IVitreousAgentTools.PreviewAsync"/>).</summary>
    public bool IsDryRun { get; }

    /// <summary>How the call ended.</summary>
    public AgentToolOutcome Outcome { get; }

    /// <summary>
    /// The <see cref="Error.Code"/> the model got, or <see langword="null"/> when the call succeeded
    /// or was canceled.
    /// </summary>
    public string? ErrorCode { get; }

    /// <summary>When the call started.</summary>
    public DateTimeOffset StartedAt { get; }

    /// <summary>How long the call took, from the arguments arriving to the output being ready.</summary>
    public TimeSpan Duration { get; }

    /// <summary>
    /// Whether the result came from the <c>Vitreous.Caching</c> cache instead of the handler.
    /// </summary>
    public bool IsCacheHit { get; }
}
