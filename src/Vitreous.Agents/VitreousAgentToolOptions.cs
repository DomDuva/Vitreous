using System.Text.Json.Serialization;

namespace Vitreous.Agents;

/// <summary>Options for <c>AddVitreousAgentTools</c>.</summary>
public sealed class VitreousAgentToolOptions
{
    /// <summary>
    /// Options used to read tool arguments, write tool results and build the argument schemas.
    /// Default: a copy of <see cref="AIJsonUtilities.DefaultOptions"/> (string enums, nulls left out)
    /// with camelCase names, case-insensitive reads, no indentation, and required constructor
    /// parameters and nullable annotations enforced.
    /// </summary>
    /// <remarks>
    /// Trimmed and Native AOT apps must set options whose
    /// <see cref="JsonSerializerOptions.TypeInfoResolver"/> includes a
    /// <see cref="JsonSerializerContext"/> with every tool's request and result type, for example
    /// <c>JsonTypeInfoResolver.Combine(AppJsonContext.Default, AIJsonUtilities.DefaultOptions.TypeInfoResolver)</c>.
    /// </remarks>
    public JsonSerializerOptions JsonSerializerOptions { get; set; } = CreateDefaultJsonSerializerOptions();

    /// <summary>
    /// The risk levels whose tools need approval before each call. Those tools are exposed as
    /// <see cref="ApprovalRequiredAIFunction"/>, which Agent Framework turns into a
    /// <see cref="ToolApprovalRequestContent"/> for the caller. Default: <see cref="ToolRisk.Write"/>
    /// and <see cref="ToolRisk.Destructive"/>.
    /// </summary>
    /// <remarks>
    /// Removing <see cref="ToolRisk.Destructive"/> also needs <see cref="AllowUnattendedDestructive"/>.
    /// </remarks>
    public ISet<ToolRisk> RequireApprovalFor { get; } = new HashSet<ToolRisk> { ToolRisk.Write, ToolRisk.Destructive };

    /// <summary>
    /// Allows <see cref="ToolRisk.Destructive"/> tools to run without approval when
    /// <see cref="RequireApprovalFor"/> leaves them out. Without it that configuration fails at
    /// startup. A warning is logged when destructive tools run unattended.
    /// </summary>
    public bool AllowUnattendedDestructive { get; set; }

    /// <summary>
    /// The call limits for every tool that has no entry in <see cref="Budgets"/>. Default: no limits.
    /// </summary>
    public AgentToolBudget DefaultBudget
    {
        get => _defaultBudget;
        set => _defaultBudget = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// The call limits of single tools, by tool name. They replace <see cref="DefaultBudget"/> for
    /// that tool. A name that matches no tool fails at startup.
    /// </summary>
    /// <example>
    /// <code>
    /// options.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 20 };
    /// options.Budgets["k8s_restart_deployment"] = new AgentToolBudget { MaxCallsPerRun = 2, MaxCallsPerMinute = 5 };
    /// </code>
    /// </example>
    public IDictionary<string, AgentToolBudget> Budgets { get; } = new Dictionary<string, AgentToolBudget>(StringComparer.Ordinal);

    private AgentToolBudget _defaultBudget = new();

    internal static JsonSerializerOptions CreateDefaultJsonSerializerOptions() =>
        new(AIJsonUtilities.DefaultOptions)
        {
            PropertyNamingPolicy                  = JsonNamingPolicy.CamelCase,
            WriteIndented                         = false,
            PropertyNameCaseInsensitive           = true,
            RespectNullableAnnotations            = true,
            RespectRequiredConstructorParameters  = true,
        };
}
