// DocFX compiles with a Roslyn that reports [Experimental] (Vitreous.Agents) as obsolete (CS0612).
#pragma warning disable CS0612
using Microsoft.Extensions.Logging;

namespace Vitreous.DevUI.Tracing;

/// <summary>
/// Category of dispatched message — used for UI filtering.
/// </summary>
public enum MessageCategory
{
    Command,
    Query,
    Notification,
    StreamQuery
}

/// <summary>
/// Indicates which lifecycle event a stream trace represents.
/// </summary>
public enum StreamPhase
{
    /// <summary>The stream was opened (setup completed, items may start flowing).</summary>
    Opened,

    /// <summary>The stream enumerator was disposed (all items consumed or iteration abandoned).</summary>
    Closed
}

/// <summary>
/// A single log entry captured from an <see cref="ILogger"/> call made inside a handler.
/// </summary>
public sealed record TraceLogEntry(
    LogLevel Level,
    string Message,
    DateTimeOffset Timestamp);

/// <summary>
/// A complete record of one command, query, or notification dispatch.
/// Captured by <see cref="TracingBehavior{TMessage,TResult}"/> and stored in <see cref="TraceStore"/>.
/// </summary>
public sealed class ExecutionTrace
{
    /// <summary>Unique identifier for this trace.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>Wall-clock time when dispatch began.</summary>
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Simple name of the message type (e.g. "CreateOrderCommand").</summary>
    public string MessageType { get; init; } = string.Empty;

    /// <summary>Fully-qualified name of the message type.</summary>
    public string MessageTypeFullName { get; init; } = string.Empty;

    /// <summary>Whether this is a Command, Query, or Notification.</summary>
    public MessageCategory Category { get; init; }

    /// <summary>Simple name of the handler type.</summary>
    public string HandlerType { get; init; } = string.Empty;

    /// <summary>How long the full dispatch (including pipeline) took.</summary>
    public TimeSpan Duration { get; init; }

    /// <summary><see langword="true"/> when <see cref="Result{T}.IsSuccess"/> was true.</summary>
    public bool IsSuccess { get; init; }

    /// <summary>
    /// <see langword="true"/> when the result was served from cache rather than from the handler.
    /// Always <see langword="false"/> when <c>Vitreous.Caching</c> is not registered.
    /// </summary>
    public bool IsCacheHit { get; init; }

    /// <summary>Populated when <see cref="IsSuccess"/> is <see langword="false"/>.</summary>
    public ErrorSnapshot? Error { get; init; }

    /// <summary>JSON-serialized input message, with sensitive values masked.</summary>
    public string? SerializedInput { get; init; }

    /// <summary>JSON-serialized output/result, with sensitive values masked.</summary>
    public string? SerializedOutput { get; init; }

    /// <summary>Structured log entries captured from handlers during this dispatch.</summary>
    public IReadOnlyList<TraceLogEntry> Logs { get; init; } = Array.Empty<TraceLogEntry>();

    /// <summary>Optional correlation identifier from <c>Activity.Current</c> or HTTP headers.</summary>
    public string? CorrelationId { get; init; }

    /// <summary>
    /// The agent tool call this dispatch ran in, or <see langword="null"/> when it was not part of
    /// one. Every dispatch of a call, including the ones its handler sends, has the same call.
    /// </summary>
    public AgentToolTrace? AgentTool { get; init; }

    // ── Stream-specific properties ─────────────────────────────────────────────

    /// <summary>
    /// Shared identifier linking the "opened" and "closed" traces of a single stream dispatch.
    /// <see langword="null"/> for non-stream traces.
    /// </summary>
    public Guid? StreamId { get; init; }

    /// <summary>
    /// Indicates whether this trace is the "opened" or "closed" event of a stream.
    /// <see langword="null"/> for non-stream traces.
    /// </summary>
    public StreamPhase? StreamPhase { get; init; }

    /// <summary>
    /// Number of items yielded before the enumerator was disposed.
    /// Only populated on <see cref="Tracing.StreamPhase.Closed"/> traces;
    /// <see langword="null"/> otherwise.
    /// </summary>
    public int? ItemCount { get; init; }
}

/// <summary>
/// A snapshot of an <see cref="Error"/> or exception that is safe to serialize.
/// <see cref="ExceptionType"/> and <see cref="StackTrace"/> are set when an exception is involved:
/// thrown by the pipeline, or attached to the error (see <see cref="Vitreous.Error.Exception"/>).
/// </summary>
public sealed record ErrorSnapshot(string Code, string Message, string? ExceptionType = null, string? StackTrace = null)
{
    /// <summary>Snapshot of an exception thrown during dispatch.</summary>
    public static ErrorSnapshot FromException(Exception exception) =>
        new("EXCEPTION", exception.Message, exception.GetType().FullName, exception.ToString());

    /// <summary>Snapshot of a failure <see cref="Vitreous.Error"/>.</summary>
    public static ErrorSnapshot FromError(Vitreous.Error error) =>
        new(error.Code, error.Message, error.Exception?.GetType().FullName, error.Exception?.ToString());
}

/// <summary>The agent tool call a traced dispatch ran in (see <c>Vitreous.Agents</c>).</summary>
/// <param name="ToolName">The tool name the model called.</param>
/// <param name="CallId">The model's function call id, when the host passed it.</param>
/// <param name="RunId">The agent run id, when the host passed it.</param>
/// <param name="Risk">The tool's risk level: <c>read</c>, <c>write</c> or <c>destructive</c>.</param>
/// <param name="IsDryRun">Whether the call was a preview.</param>
public sealed record AgentToolTrace(string ToolName, string? CallId, string? RunId, string Risk, bool IsDryRun)
{
    /// <summary>The agent tool call in progress, or <see langword="null"/> outside one.</summary>
    internal static AgentToolTrace? FromCurrent() =>
        Vitreous.Agents.AgentToolCall.Current is { } call ? From(call.Tool, call.CallId, call.RunId, call.IsDryRun) : null;

    internal static AgentToolTrace From(Vitreous.Agents.VitreousAgentToolDescriptor tool, string? callId, string? runId, bool isDryRun) =>
        new(tool.Name, callId, runId, tool.Risk.ToString().ToLowerInvariant(), isDryRun);
}
