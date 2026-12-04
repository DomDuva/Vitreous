namespace Vitreous.Agents;

/// <summary>Describes one agent tool: its name, schema, risk and the message it sends.</summary>
public sealed class VitreousAgentToolDescriptor
{
    internal VitreousAgentToolDescriptor(
        string name,
        string description,
        Type requestType,
        Type resultType,
        AgentToolKind kind,
        ToolRisk risk,
        bool supportsDryRun,
        IReadOnlyList<string> tags,
        bool requiresApproval,
        JsonElement jsonSchema)
    {
        Name             = name;
        Description      = description;
        RequestType      = requestType;
        ResultType       = resultType;
        Kind             = kind;
        Risk             = risk;
        SupportsDryRun   = supportsDryRun;
        Tags             = tags;
        RequiresApproval = requiresApproval;
        JsonSchema       = jsonSchema;
    }

    /// <summary>The tool name the model sees.</summary>
    public string Name { get; }

    /// <summary>The tool description the model sees. Empty when the message has none.</summary>
    public string Description { get; }

    /// <summary>The command or query type the tool sends.</summary>
    public Type RequestType { get; }

    /// <summary>The success value type, or <see cref="Unit"/> for a command with no result.</summary>
    public Type ResultType { get; }

    /// <summary>Whether the tool sends a command or a query.</summary>
    public AgentToolKind Kind { get; }

    /// <summary>The effective risk level.</summary>
    public ToolRisk Risk { get; }

    /// <summary>Whether the handler supports a dry run.</summary>
    public bool SupportsDryRun { get; }

    /// <summary>The tags from <see cref="AgentToolAttribute.Tags"/>.</summary>
    public IReadOnlyList<string> Tags { get; }

    /// <summary>
    /// Whether the tool is exposed as an <see cref="ApprovalRequiredAIFunction"/>, so the caller
    /// must approve each call before it runs.
    /// </summary>
    public bool RequiresApproval { get; }

    /// <summary>The JSON schema of the tool's arguments.</summary>
    public JsonElement JsonSchema { get; }

    /// <inheritdoc/>
    public override string ToString() => $"{Name} ({RequestType.Name}, {Risk})";
}
