namespace Vitreous.Agents;

/// <summary>
/// Makes a command or query callable by an AI agent. Vitreous.Agents turns each marked message
/// into an <see cref="AIFunction"/> that sends it through <see cref="ISender"/>, so the
/// handler, its behaviors and its <see cref="Result"/> work the same as for any other caller.
/// </summary>
/// <remarks>
/// Goes on a type that implements <see cref="ICommand"/>, <see cref="ICommand{TResult}"/> or
/// <see cref="IQuery{TResult}"/>. The tool description is <see cref="Description"/>, else a
/// <see cref="System.ComponentModel.DescriptionAttribute"/> on the type, else the type's XML doc
/// summary. Write it for the model: it is the prompt that decides when the tool is called.
/// </remarks>
/// <example>
/// <code>
/// /// &lt;summary&gt;Restarts a Kubernetes deployment by rolling its pods.&lt;/summary&gt;
/// /// &lt;param name="Namespace"&gt;Namespace of the deployment.&lt;/param&gt;
/// /// &lt;param name="Name"&gt;Name of the deployment.&lt;/param&gt;
/// [AgentTool("k8s_restart_deployment", Risk = ToolRisk.Write)]
/// public sealed record RestartDeployment(string Namespace, string Name) : ICommand&lt;RolloutStatus&gt;;
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class AgentToolAttribute : Attribute
{
    private ToolRisk? _risk;

    /// <summary>
    /// Marks the message as an agent tool named after the type, in snake_case and without a
    /// <c>Command</c> or <c>Query</c> suffix (<c>GetOrderQuery</c> becomes <c>get_order</c>).
    /// </summary>
    public AgentToolAttribute()
    {
    }

    /// <summary>Marks the message as an agent tool with the given name.</summary>
    /// <param name="name">
    /// The tool name the model sees: 1 to 64 letters, digits, underscores or hyphens.
    /// </param>
    public AgentToolAttribute(string name)
    {
        Name = name;
    }

    /// <summary>The tool name, or <see langword="null"/> to derive it from the type name.</summary>
    public string? Name { get; }

    /// <summary>
    /// The tool description the model sees. Overrides a
    /// <see cref="System.ComponentModel.DescriptionAttribute"/> and the XML doc summary.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// How much harm the tool can do. When not set, queries are <see cref="ToolRisk.Read"/> and
    /// commands are <see cref="ToolRisk.Write"/>; read <see cref="VitreousAgentToolDescriptor.Risk"/>
    /// for the effective value.
    /// </summary>
    public ToolRisk Risk
    {
        get => _risk ?? ToolRisk.Read;
        set => _risk = value;
    }

    /// <summary>
    /// Whether the handler supports a dry run, in which it reports what it would do without doing it.
    /// </summary>
    public bool SupportsDryRun { get; set; }

    /// <summary>
    /// Free-form tags for grouping tools, for example to give an agent only the tools of one area.
    /// </summary>
    public string[]? Tags { get; set; }

    // The risk set in the attribute, or null for the default of the message kind.
    internal ToolRisk? ExplicitRisk => _risk;
}
