using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Vitreous.Agents.Internal;

internal sealed class VitreousAgentTools : IVitreousAgentTools
{
    private readonly Dictionary<string, AIFunction> _byName;
    private readonly Dictionary<AIFunction, VitreousAgentToolDescriptor> _descriptors;

    public VitreousAgentTools(
        IEnumerable<AgentToolRegistration> registrations,
        VitreousAgentToolOptions options,
        IServiceScopeFactory scopeFactory,
        ILoggerFactory loggerFactory)
    {
        ValidateApprovalPolicy(options);

        var logger  = loggerFactory.CreateLogger("Vitreous.Agents");
        var runtime = new AgentToolRuntime(scopeFactory, options.JsonSerializerOptions, logger);

        _byName      = new Dictionary<string, AIFunction>(StringComparer.Ordinal);
        _descriptors = new Dictionary<AIFunction, VitreousAgentToolDescriptor>();
        var requestTypes = new Dictionary<Type, string>();

        foreach (var registration in registrations)
        {
            // The same message registered twice (scanned and by hand): keep the first.
            if (requestTypes.ContainsKey(registration.RequestType))
                continue;

            var descriptor = Describe(registration, options);
            if (_byName.TryGetValue(descriptor.Name, out var existing))
            {
                throw new InvalidOperationException(
                    $"Two agent tools are named '{descriptor.Name}': {_descriptors[existing].RequestType} and " +
                    $"{registration.RequestType}. Give one of them a name with [AgentTool(\"...\")].");
            }

            var tool = registration.CreateTool(descriptor, runtime);
            AIFunction function = descriptor.RequiresApproval ? new ApprovalRequiredAIFunction(tool) : tool;

            _byName[descriptor.Name] = function;
            _descriptors[function]   = descriptor;
            requestTypes[registration.RequestType] = descriptor.Name;
        }

        Tools       = _byName.Values.OrderBy(t => t.Name, StringComparer.Ordinal).ToArray();
        Descriptors = Tools.Select(t => _descriptors[t]).ToArray();

        var unattended = Descriptors.Where(d => d.Risk == ToolRisk.Destructive && !d.RequiresApproval).ToArray();
        if (unattended.Length > 0)
            AgentToolLog.UnattendedDestructive(logger, string.Join(", ", unattended.Select(d => d.Name)));
    }

    public IReadOnlyList<AIFunction> Tools { get; }

    public IReadOnlyList<VitreousAgentToolDescriptor> Descriptors { get; }

    public IReadOnlyList<AIFunction> GetTools(Func<VitreousAgentToolDescriptor, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return Tools.Where(t => predicate(_descriptors[t])).ToArray();
    }

    public bool TryGetTool(string name, [NotNullWhen(true)] out AIFunction? tool)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _byName.TryGetValue(name, out tool);
    }

    private static void ValidateApprovalPolicy(VitreousAgentToolOptions options)
    {
        if (!options.RequireApprovalFor.Contains(ToolRisk.Destructive) && !options.AllowUnattendedDestructive)
        {
            throw new InvalidOperationException(
                "VitreousAgentToolOptions.RequireApprovalFor leaves out ToolRisk.Destructive, so destructive " +
                "tools would run without approval. Set AllowUnattendedDestructive = true if that is intended.");
        }
    }

    private static VitreousAgentToolDescriptor Describe(AgentToolRegistration registration, VitreousAgentToolOptions options)
    {
        var requestType = registration.RequestType;
        var attribute = requestType.GetCustomAttribute<AgentToolAttribute>()
            ?? throw new InvalidOperationException(
                $"{requestType} is registered as an agent tool but has no [AgentTool] attribute.");

        var name = attribute.Name ?? ToolNames.FromType(requestType);
        if (!ToolNames.IsValid(name))
        {
            throw new InvalidOperationException(
                $"'{name}' ({requestType}) is not a valid agent tool name: use 1 to {ToolNames.MaxLength} " +
                "letters, digits, underscores or hyphens.");
        }

        var risk = attribute.ExplicitRisk
            ?? (registration.Kind == AgentToolKind.Query ? ToolRisk.Read : ToolRisk.Write);

        return new VitreousAgentToolDescriptor(
            name,
            ToolSchema.Description(requestType, attribute, registration.Docs),
            requestType,
            registration.ResultType,
            registration.Kind,
            risk,
            attribute.SupportsDryRun,
            attribute.Tags ?? [],
            requiresApproval: options.RequireApprovalFor.Contains(risk),
            ToolSchema.Create(requestType, options.JsonSerializerOptions, registration.Docs));
    }
}
