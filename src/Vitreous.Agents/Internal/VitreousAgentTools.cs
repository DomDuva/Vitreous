using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Vitreous.Agents.Internal;

internal sealed class VitreousAgentTools : IVitreousAgentTools
{
    private readonly Dictionary<string, AIFunction> _byName;
    private readonly Dictionary<string, VitreousAgentTool> _tools;
    private readonly Dictionary<AIFunction, VitreousAgentToolDescriptor> _descriptors;

    public VitreousAgentTools(
        IEnumerable<AgentToolRegistration> registrations,
        VitreousAgentToolOptions options,
        IServiceScopeFactory scopeFactory,
        ILoggerFactory loggerFactory,
        TimeProvider timeProvider)
    {
        ValidateApprovalPolicy(options);

        var logger  = loggerFactory.CreateLogger("Vitreous.Agents");
        var runtime = new AgentToolRuntime(scopeFactory, options.JsonSerializerOptions, timeProvider, logger);

        _byName      = new Dictionary<string, AIFunction>(StringComparer.Ordinal);
        _tools       = new Dictionary<string, VitreousAgentTool>(StringComparer.Ordinal);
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

            var budget = options.Budgets.TryGetValue(descriptor.Name, out var own) ? own : options.DefaultBudget;
            var tool = registration.CreateTool(descriptor, runtime, ToolBudget.Create(descriptor.Name, budget, timeProvider, logger));
            AIFunction function = descriptor.RequiresApproval ? new ApprovalRequiredAIFunction(tool) : tool;

            _byName[descriptor.Name] = function;
            _tools[descriptor.Name]  = tool;
            _descriptors[function]   = descriptor;
            requestTypes[registration.RequestType] = descriptor.Name;
        }

        var unknownBudgets = options.Budgets.Keys.Where(name => !_byName.ContainsKey(name)).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        if (unknownBudgets.Length > 0)
        {
            throw new InvalidOperationException(
                $"VitreousAgentToolOptions.Budgets has entries for tools that do not exist: {string.Join(", ", unknownBudgets)}. " +
                $"The tools are: {string.Join(", ", _byName.Keys.OrderBy(n => n, StringComparer.Ordinal))}.");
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

    public IReadOnlyList<AIFunction> ForRun(
        string runId,
        IReadOnlyDictionary<object, object?>? items = null,
        Func<VitreousAgentToolDescriptor, bool>? predicate = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(runId);

        var context = new Dictionary<object, object?>();
        if (items is not null)
        {
            foreach (var (key, value) in items)
                context[key] = value;
        }
        context[AgentToolCall.RunIdKey] = runId;

        var result = new List<AIFunction>(Tools.Count);
        foreach (var function in Tools)
        {
            var descriptor = _descriptors[function];
            if (predicate is not null && !predicate(descriptor))
                continue;

            AIFunction scoped = new RunScopedFunction(_tools[descriptor.Name], context);
            result.Add(descriptor.RequiresApproval ? new ApprovalRequiredAIFunction(scoped) : scoped);
        }
        return result;
    }

    public async ValueTask<JsonElement?> PreviewAsync(
        FunctionCallContent call,
        IDictionary<object, object?>? context = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (!_tools.TryGetValue(call.Name, out var tool))
            throw new ArgumentException($"No agent tool is named '{call.Name}'.", nameof(call));

        if (!tool.Descriptor.SupportsDryRun)
            return null;

        var items = context is null ? new Dictionary<object, object?>() : new Dictionary<object, object?>(context);
        if (!string.IsNullOrEmpty(call.CallId))
            items.TryAdd(AgentToolCall.CallIdKey, call.CallId);

        var arguments = new AIFunctionArguments(call.Arguments ?? new Dictionary<string, object?>()) { Context = items };
        return await tool.RunAsync(arguments, dryRun: true, cancellationToken).ConfigureAwait(false);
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

/// <summary>A tool that adds the run's values to the context of every call.</summary>
internal sealed class RunScopedFunction(VitreousAgentTool tool, IReadOnlyDictionary<object, object?> context)
    : DelegatingAIFunction(tool)
{
    protected override ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        var merged = arguments.Context is { } existing ? new Dictionary<object, object?>(existing) : new Dictionary<object, object?>();
        foreach (var (key, value) in context)
            merged.TryAdd(key, value);

        arguments.Context = merged;
        return base.InvokeCoreAsync(arguments, cancellationToken);
    }
}
