namespace Vitreous.Agents.Internal;

/// <summary>
/// The call counters of one tool. Calls are counted before their arguments are read, so a model
/// that keeps sending bad arguments runs out of budget too.
/// </summary>
internal sealed class ToolBudget
{
    public const string ErrorCode = "BUDGET_EXCEEDED";

    // Per-run counters of runs idle this long are dropped, so a long-running host doesn't keep
    // every run it ever saw. A run that comes back after that starts counting again.
    private static readonly TimeSpan s_runRetention = TimeSpan.FromHours(24);
    private static readonly TimeSpan s_sweepInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan s_window = TimeSpan.FromMinutes(1);

    private readonly string _toolName;
    private readonly int? _maxPerRun;
    private readonly int? _maxPerMinute;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;

    private readonly object _gate = new();
    private readonly Dictionary<string, RunCounter> _runs = new(StringComparer.Ordinal);
    private readonly Queue<long> _recent = new();   // timestamps of the calls in the last minute
    private long _nextSweep;
    private bool _warnedNoRunId;

    private ToolBudget(string toolName, AgentToolBudget budget, TimeProvider time, ILogger logger)
    {
        _toolName     = toolName;
        _maxPerRun    = budget.MaxCallsPerRun;
        _maxPerMinute = budget.MaxCallsPerMinute;
        _time         = time;
        _logger       = logger;
    }

    /// <summary>The budget of <paramref name="toolName"/>, or null when it has no limits.</summary>
    public static ToolBudget? Create(string toolName, AgentToolBudget budget, TimeProvider time, ILogger logger) =>
        budget.MaxCallsPerRun is null && budget.MaxCallsPerMinute is null
            ? null
            : new ToolBudget(toolName, budget, time, logger);

    /// <summary>Counts a call, or returns the error for the model when it is over a limit.</summary>
    public Error? TryConsume(string? runId)
    {
        var now = _time.GetTimestamp();

        lock (_gate)
        {
            RunCounter? run = null;
            if (_maxPerRun is { } maxPerRun)
            {
                if (runId is null)
                {
                    if (!_warnedNoRunId)
                    {
                        _warnedNoRunId = true;
                        AgentToolLog.NoRunId(_logger, _toolName, AgentToolCall.RunIdKey);
                    }
                }
                else
                {
                    Sweep(now);
                    if (!_runs.TryGetValue(runId, out run))
                        _runs[runId] = run = new RunCounter();

                    if (run.Calls >= maxPerRun)
                    {
                        run.LastCall = now;
                        return Error.Custom(ErrorCode,
                            $"{_toolName} may be called at most {Times(maxPerRun)} per run, and this run has used them all. " +
                            "Do not call it again; finish with what you have.");
                    }
                }
            }

            if (_maxPerMinute is { } maxPerMinute)
            {
                while (_recent.Count > 0 && _time.GetElapsedTime(_recent.Peek(), now) >= s_window)
                    _recent.Dequeue();

                if (_recent.Count >= maxPerMinute)
                {
                    var wait = s_window - _time.GetElapsedTime(_recent.Peek(), now);
                    var seconds = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds));
                    return Error.Custom(ErrorCode,
                        $"{_toolName} may be called at most {Times(maxPerMinute)} per minute. " +
                        $"Wait {seconds} seconds before calling it again, or finish with what you have.");
                }

                _recent.Enqueue(now);
            }

            if (run is not null)
            {
                run.Calls++;
                run.LastCall = now;
            }

            return null;
        }
    }

    private static string Times(int count) => count == 1 ? "once" : $"{count} times";

    private void Sweep(long now)
    {
        if (now < _nextSweep)
            return;

        _nextSweep = now + (long)(s_sweepInterval.TotalSeconds * _time.TimestampFrequency);

        List<string>? idle = null;
        foreach (var (id, counter) in _runs)
        {
            if (_time.GetElapsedTime(counter.LastCall, now) >= s_runRetention)
                (idle ??= []).Add(id);
        }

        if (idle is not null)
        {
            foreach (var id in idle)
                _runs.Remove(id);
        }
    }

    private sealed class RunCounter
    {
        public int Calls;
        public long LastCall;
    }
}
