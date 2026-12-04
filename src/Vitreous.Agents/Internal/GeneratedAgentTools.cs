using System.ComponentModel;

namespace Vitreous.Agents.Internal;

/// <summary>
/// Agent tool registrations written by the Vitreous source generator into
/// <c>AddVitreousHandlers()</c>. Not intended for direct use: call
/// <see cref="VitreousAgentToolsServiceCollectionExtensions.AddVitreousAgentCommand{TCommand, TResult}"/>
/// and its siblings instead.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class GeneratedAgentTools
{
    /// <summary>Registers <typeparamref name="TCommand"/> as an agent tool with the docs read at build time.</summary>
    public static void AddCommand<TCommand, TResult>(IServiceCollection services, GeneratedAgentToolDocs? docs)
        where TCommand : ICommand<TResult>
        => VitreousAgentToolsServiceCollectionExtensions.AddCommandTool<TCommand, TResult>(services, docs);

    /// <summary>Registers <typeparamref name="TCommand"/>, a command with no result, as an agent tool with the docs read at build time.</summary>
    public static void AddCommand<TCommand>(IServiceCollection services, GeneratedAgentToolDocs? docs)
        where TCommand : ICommand
        => VitreousAgentToolsServiceCollectionExtensions.AddCommandTool<TCommand>(services, docs);

    /// <summary>Registers <typeparamref name="TQuery"/> as an agent tool with the docs read at build time.</summary>
    public static void AddQuery<TQuery, TResult>(IServiceCollection services, GeneratedAgentToolDocs? docs)
        where TQuery : IQuery<TResult>
        => VitreousAgentToolsServiceCollectionExtensions.AddQueryTool<TQuery, TResult>(services, docs);
}

/// <summary>
/// The doc comments of one agent tool, read by the Vitreous source generator at build time, so the
/// tool and its parameters have descriptions even where no XML documentation file is deployed
/// (Native AOT, single-file, or a project without <c>GenerateDocumentationFile</c>). Not intended
/// for direct use.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class GeneratedAgentToolDocs
{
    private Dictionary<(Type DeclaringType, string Name), string>? _properties;

    /// <summary>Creates the docs of a tool whose message has the given summary (or none).</summary>
    public GeneratedAgentToolDocs(string? summary)
    {
        Summary = summary;
    }

    // The message type's <summary>, flattened to one line.
    internal string? Summary { get; }

    /// <summary>
    /// Adds the description of property <paramref name="name"/> declared by <paramref name="declaringType"/>:
    /// its <c>&lt;summary&gt;</c>, or the declaring record's <c>&lt;param&gt;</c>.
    /// </summary>
    public GeneratedAgentToolDocs Property(Type declaringType, string name, string description)
    {
        ArgumentNullException.ThrowIfNull(declaringType);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(description);

        (_properties ??= new())[(declaringType, name)] = description;
        return this;
    }

    internal string? ForProperty(Type declaringType, string name) =>
        _properties is not null && _properties.TryGetValue((declaringType, name), out var description) ? description : null;
}
