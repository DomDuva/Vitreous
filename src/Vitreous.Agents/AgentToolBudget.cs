namespace Vitreous.Agents;

/// <summary>
/// Limits how often one agent tool can be called, so a model stuck in a loop can't call it without
/// end. A call over a limit does not run: the model gets a <c>BUDGET_EXCEEDED</c> error as tool
/// output, so it can finish with what it has.
/// </summary>
/// <remarks>
/// Set the limits for every tool with <see cref="VitreousAgentToolOptions.DefaultBudget"/>, and for
/// one tool with <see cref="VitreousAgentToolOptions.Budgets"/>. Previews
/// (<see cref="IVitreousAgentTools.PreviewAsync"/>) are not counted.
/// </remarks>
public sealed class AgentToolBudget
{
    private readonly int? _maxCallsPerRun;
    private readonly int? _maxCallsPerMinute;

    /// <summary>
    /// The most calls of the tool in one agent run, or <see langword="null"/> for no limit.
    /// Calls are grouped by the run id the host passes under <see cref="AgentToolCall.RunIdKey"/>;
    /// calls without one are not counted (and a warning is logged once per tool).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int? MaxCallsPerRun
    {
        get => _maxCallsPerRun;
        init => _maxCallsPerRun = Positive(value);
    }

    /// <summary>
    /// The most calls of the tool in any 60 seconds, over all runs, or <see langword="null"/> for
    /// no limit. Use it to protect a rate-limited API behind the tool.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int? MaxCallsPerMinute
    {
        get => _maxCallsPerMinute;
        init => _maxCallsPerMinute = Positive(value);
    }

    private static int? Positive(int? value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (value is < 1)
            throw new ArgumentOutOfRangeException(name, value, "A budget must allow at least one call; use null for no limit.");
        return value;
    }
}
