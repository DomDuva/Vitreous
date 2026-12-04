namespace Vitreous.Agents.Internal;

/// <summary>
/// The audit sink that is always registered: one log line per call, without the arguments (which
/// can hold personal data even when nothing is marked <see cref="SensitiveAttribute"/>).
/// </summary>
internal sealed partial class LoggingAuditSink(ILoggerFactory loggerFactory) : IAgentToolAuditSink
{
    public const string Category = "Vitreous.Agents.Audit";

    private readonly ILogger _logger = loggerFactory.CreateLogger(Category);

    public ValueTask WriteAsync(AgentToolAuditEntry entry, CancellationToken cancellationToken)
    {
        Called(
            _logger,
            entry.Tool.Name,
            entry.Outcome,
            entry.ErrorCode,
            entry.Duration.TotalMilliseconds,
            entry.CallId,
            entry.RunId,
            entry.IsCacheHit,
            entry.IsDryRun);

        return default;
    }

    [LoggerMessage(
        EventId = 10,
        Level = LogLevel.Information,
        Message = "Agent tool {ToolName}: {Outcome} in {DurationMs:0.0} ms (error {ErrorCode}, call {CallId}, run {RunId}, cache hit {IsCacheHit}, dry run {IsDryRun})")]
    private static partial void Called(
        ILogger logger,
        string toolName,
        AgentToolOutcome outcome,
        string? errorCode,
        double durationMs,
        string? callId,
        string? runId,
        bool isCacheHit,
        bool isDryRun);
}
