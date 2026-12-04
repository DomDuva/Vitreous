using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Reflection;

namespace Vitreous.Agents.Internal;

/// <summary>
/// One span and one counter per agent tool call, on the <c>Vitreous</c> ActivitySource and Meter,
/// so an app that already listens to Vitreous gets them with no extra setup.
/// </summary>
/// <remarks>
/// The span is not the OpenTelemetry GenAI <c>execute_tool</c> span: Agent Framework and
/// Microsoft.Extensions.AI's FunctionInvokingChatClient create that one, and this span nests under
/// it. It carries the GenAI tool attributes so the two line up, and the dispatch span nests under
/// it. The GenAI conventions are still in development (2026-12), so their names live here only.
/// </remarks>
internal static class AgentToolTelemetry
{
    // GenAI semantic conventions (development; github.com/open-telemetry/semantic-conventions-genai).
    public const string ToolNameTag   = "gen_ai.tool.name";
    public const string ToolCallIdTag = "gen_ai.tool.call.id";
    public const string ToolTypeTag   = "gen_ai.tool.type";

    // Vitreous.
    public const string RiskTag    = "vitreous.agent.risk";
    public const string RunIdTag   = "vitreous.agent.run_id";
    public const string DryRunTag  = "vitreous.agent.dry_run";
    public const string OutcomeTag = "vitreous.agent.outcome";
    public const string CacheHitTag = "vitreous.agent.cache_hit";
    public const string ErrorTypeTag = "error.type";

    private static readonly string? s_version =
        typeof(AgentToolTelemetry).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?.Split('+')[0];

    // Same names as Vitreous core's source and meter: listeners subscribe by name.
    private static readonly ActivitySource s_source = new(VitreousTelemetry.ActivitySourceName, s_version);
    private static readonly Meter s_meter = new(VitreousTelemetry.MeterName, s_version);

    private static readonly Counter<long> s_calls = s_meter.CreateCounter<long>(
        "vitreous.agent_tool.calls",
        unit: "{call}",
        description: "Agent tool calls, by tool and outcome.");

    public static Activity? Start(VitreousAgentToolDescriptor tool, AgentToolCall call)
    {
        var activity = s_source.StartActivity($"vitreous agent_tool {tool.Name}", ActivityKind.Internal);
        if (activity is { IsAllDataRequested: true })
        {
            activity.SetTag(ToolNameTag, tool.Name);
            activity.SetTag(ToolTypeTag, "function");
            activity.SetTag(RiskTag, RiskName(tool.Risk));
            if (call.CallId is not null) activity.SetTag(ToolCallIdTag, call.CallId);
            if (call.RunId is not null) activity.SetTag(RunIdTag, call.RunId);
            if (call.IsDryRun) activity.SetTag(DryRunTag, true);
        }
        return activity;
    }

    public static void Stop(Activity? activity, VitreousAgentToolDescriptor tool, AgentToolOutcome outcome, string? errorCode, bool isCacheHit)
    {
        var outcomeName = OutcomeName(outcome);

        if (s_calls.Enabled)
        {
            s_calls.Add(1,
                new KeyValuePair<string, object?>(ToolNameTag, tool.Name),
                new KeyValuePair<string, object?>(OutcomeTag, outcomeName));
        }

        if (activity is null)
            return;

        if (activity.IsAllDataRequested)
        {
            activity.SetTag(OutcomeTag, outcomeName);
            if (isCacheHit) activity.SetTag(CacheHitTag, true);
            if (errorCode is not null) activity.SetTag(ErrorTypeTag, errorCode);
        }

        if (outcome is not (AgentToolOutcome.Succeeded or AgentToolOutcome.Canceled))
            activity.SetStatus(ActivityStatusCode.Error, errorCode);

        activity.Dispose();
    }

    public static string RiskName(ToolRisk risk) => risk switch
    {
        ToolRisk.Read        => "read",
        ToolRisk.Write       => "write",
        ToolRisk.Destructive => "destructive",
        _                    => risk.ToString().ToLowerInvariant(),
    };

    private static string OutcomeName(AgentToolOutcome outcome) => outcome switch
    {
        AgentToolOutcome.Succeeded        => "succeeded",
        AgentToolOutcome.Failed           => "failed",
        AgentToolOutcome.InvalidArguments => "invalid_arguments",
        AgentToolOutcome.BudgetExceeded   => "budget_exceeded",
        AgentToolOutcome.Faulted          => "faulted",
        AgentToolOutcome.Canceled         => "canceled",
        _                                 => outcome.ToString().ToLowerInvariant(),
    };
}
