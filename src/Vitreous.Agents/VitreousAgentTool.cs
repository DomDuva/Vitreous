namespace Vitreous.Agents;

/// <summary>
/// An <see cref="AIFunction"/> that sends one Vitreous command or query. Each call binds the
/// arguments to the request, sends it in a new DI scope, and returns the <see cref="Result"/> as
/// JSON: the value on success, and <c>{"error": code, "message": …}</c> on failure, so the model
/// can react to the error instead of the agent run failing.
/// </summary>
/// <remarks>
/// Get tools from <see cref="IVitreousAgentTools"/>. A tool that needs approval is wrapped in an
/// <see cref="ApprovalRequiredAIFunction"/>; <c>function.GetService&lt;VitreousAgentTool&gt;()</c>
/// finds this instance through the wrapper.
/// </remarks>
public abstract class VitreousAgentTool : AIFunction
{
    /// <summary>The <see cref="AITool.AdditionalProperties"/> key holding the risk level name ("read", "write" or "destructive").</summary>
    public const string RiskPropertyKey = "vitreous.risk";

    /// <summary>The <see cref="AITool.AdditionalProperties"/> key holding whether the tool supports a dry run.</summary>
    public const string DryRunPropertyKey = "vitreous.dryRun";

    private readonly IReadOnlyDictionary<string, object?> _additionalProperties;
    private readonly JsonSerializerOptions _serializerOptions;

    private protected VitreousAgentTool(VitreousAgentToolDescriptor descriptor, JsonSerializerOptions serializerOptions)
    {
        Descriptor         = descriptor;
        _serializerOptions = serializerOptions;
        _additionalProperties = new Dictionary<string, object?>
        {
            [RiskPropertyKey]   = Internal.AgentToolTelemetry.RiskName(descriptor.Risk),
            [DryRunPropertyKey] = descriptor.SupportsDryRun,
        };
    }

    /// <summary>The tool's name, schema, risk and message type.</summary>
    public VitreousAgentToolDescriptor Descriptor { get; }

    /// <inheritdoc/>
    public override string Name => Descriptor.Name;

    /// <inheritdoc/>
    public override string Description => Descriptor.Description;

    /// <inheritdoc/>
    public override JsonElement JsonSchema => Descriptor.JsonSchema;

    /// <inheritdoc/>
    public override JsonSerializerOptions JsonSerializerOptions => _serializerOptions;

    /// <inheritdoc/>
    public override IReadOnlyDictionary<string, object?> AdditionalProperties => _additionalProperties;

    /// <summary>
    /// The arguments as one JSON object, with the value of every property marked
    /// <see cref="SensitiveAttribute"/> replaced by <c>"***"</c>, as the audit records them. Use it to
    /// show a call on an approval screen without showing its secrets.
    /// </summary>
    /// <param name="arguments">The model's arguments, as in <see cref="FunctionCallContent.Arguments"/>.</param>
    /// <exception cref="JsonException">An argument value cannot be written as JSON.</exception>
    public abstract JsonElement MaskArguments(IEnumerable<KeyValuePair<string, object?>>? arguments);

    // One call: budget, binding, the send, and the audit. Previews pass dryRun: true.
    internal abstract ValueTask<JsonElement> RunAsync(AIFunctionArguments arguments, bool dryRun, CancellationToken cancellationToken);
}
