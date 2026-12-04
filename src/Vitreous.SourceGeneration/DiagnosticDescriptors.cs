using Microsoft.CodeAnalysis;

namespace Vitreous.SourceGeneration;

/// <summary>
/// Build-time diagnostic descriptors reported by the Vitreous source generator.
/// </summary>
internal static class DiagnosticDescriptors
{
    private const string Category = "Vitreous";

    /// <summary>
    /// VIT001 — A command or query type has no registered handler.
    /// </summary>
    internal static readonly DiagnosticDescriptor NoHandlerFound = new(
        id: "VIT001",
        title: "No Vitreous handler found",
        messageFormat: "No handler is registered for '{0}'. Implement 'I{1}Handler<{0}{2}>' in any project that references Vitreous.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Every ICommand<T>, ICommand, and IQuery<T> should have exactly one handler registered.");

    /// <summary>
    /// VIT002 — A command or query type has more than one handler (ambiguous dispatch).
    /// </summary>
    internal static readonly DiagnosticDescriptor MultipleHandlersFound = new(
        id: "VIT002",
        title: "Multiple Vitreous handlers found",
        messageFormat: "Multiple handlers found for '{0}': {1}. Dispatch is ambiguous — remove all but one handler.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Each ICommand<T>, ICommand, and IQuery<T> must have at most one handler.");

    /// <summary>
    /// VIT003 — An async iterator on an <c>IStreamQueryHandler</c> returns <c>IAsyncEnumerable&lt;T&gt;</c>
    /// and accepts a <c>CancellationToken</c> but is missing <c>[EnumeratorCancellation]</c>.
    /// Without this attribute, callers using <c>.WithCancellation(ct)</c> cannot cancel mid-stream.
    /// </summary>
    internal static readonly DiagnosticDescriptor MissingEnumeratorCancellation = new(
        id: "VIT003",
        title: "Missing [EnumeratorCancellation] on stream handler",
        messageFormat: "Async iterator '{0}' on '{1}' returns IAsyncEnumerable<T> and has a CancellationToken parameter, but it is not decorated with [EnumeratorCancellation]. Without this attribute, callers using .WithCancellation() cannot cancel mid-stream.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Iterator methods returning IAsyncEnumerable<T> must decorate their CancellationToken parameter with [EnumeratorCancellation] so that callers can cancel mid-stream via .WithCancellation(ct).");

    /// <summary>
    /// VIT004 — <c>[AgentTool]</c> is on a type that cannot be an agent tool.
    /// </summary>
    internal static readonly DiagnosticDescriptor InvalidAgentTool = new(
        id: "VIT004",
        title: "Type cannot be an agent tool",
        messageFormat: "'{0}' cannot be an agent tool: {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "[AgentTool] goes on a non-abstract, non-generic, accessible type that implements exactly one of ICommand, ICommand<TResult> or IQuery<TResult>.");

    /// <summary>
    /// VIT005 — two agent tools have the same name.
    /// </summary>
    internal static readonly DiagnosticDescriptor DuplicateAgentToolName = new(
        id: "VIT005",
        title: "Duplicate agent tool name",
        messageFormat: "Two or more agent tools are named '{0}': {1}. Give each a unique name with [AgentTool(\"...\")].",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The model calls a tool by its name, so every agent tool name must be unique.");

    /// <summary>
    /// VIT006 — an agent tool name that models reject.
    /// </summary>
    internal static readonly DiagnosticDescriptor InvalidAgentToolName = new(
        id: "VIT006",
        title: "Invalid agent tool name",
        messageFormat: "'{0}' ({1}) is not a valid agent tool name: use 1 to 64 letters, digits, underscores or hyphens",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "OpenAI, Anthropic and Gemini accept function names of 1 to 64 letters, digits, underscores or hyphens.");

    /// <summary>
    /// VIT007 — an agent tool with no description.
    /// </summary>
    internal static readonly DiagnosticDescriptor AgentToolWithoutDescription = new(
        id: "VIT007",
        title: "Agent tool has no description",
        messageFormat: "Agent tool '{0}' ({1}) has no description. Add an XML doc <summary>, a [Description] or AgentTool.Description: the model reads it to decide when to call the tool.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "The tool description is the prompt that tells the model what the tool does and when to call it.");

    /// <summary>
    /// VIT008 — an agent tool parameter whose type gives the model no usable schema.
    /// </summary>
    internal static readonly DiagnosticDescriptor AgentToolParameterWithoutSchema = new(
        id: "VIT008",
        title: "Agent tool parameter has no usable schema",
        messageFormat: "Parameter '{0}' of agent tool '{1}' has type '{2}', which tells the model nothing about the value to send. Use a concrete type (a record, an enum, a primitive) or a dictionary with string keys.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "The model builds tool arguments from the JSON schema. 'object' has an empty schema, and a dictionary with non-string keys has no schema for its keys.");

    /// <summary>Returns the descriptor with the given <paramref name="id"/>.</summary>
    internal static DiagnosticDescriptor ById(string id) => id switch
    {
        "VIT001" => NoHandlerFound,
        "VIT002" => MultipleHandlersFound,
        "VIT003" => MissingEnumeratorCancellation,
        "VIT004" => InvalidAgentTool,
        "VIT005" => DuplicateAgentToolName,
        "VIT006" => InvalidAgentToolName,
        "VIT007" => AgentToolWithoutDescription,
        "VIT008" => AgentToolParameterWithoutSchema,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown Vitreous diagnostic id."),
    };
}
