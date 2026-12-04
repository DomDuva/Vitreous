using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;

namespace Vitreous.SourceGeneration;

/// <summary>
/// The Vitreous and BCL type symbols the generator compares against, resolved once per
/// <see cref="Compilation"/> rather than once per analysed type declaration.
/// </summary>
internal sealed class WellKnownTypes
{
    private static readonly ConditionalWeakTable<Compilation, WellKnownTypes?> s_cache = new();

    private WellKnownTypes(Compilation compilation)
    {
        CommandHandlerWithResult = compilation.GetTypeByMetadataName("Vitreous.Abstractions.ICommandHandler`2");
        CommandHandlerVoid       = compilation.GetTypeByMetadataName("Vitreous.Abstractions.ICommandHandler`1");
        QueryHandler             = compilation.GetTypeByMetadataName("Vitreous.Abstractions.IQueryHandler`2");
        NotificationHandler      = compilation.GetTypeByMetadataName("Vitreous.Abstractions.INotificationHandler`1");
        StreamQueryHandler       = compilation.GetTypeByMetadataName("Vitreous.Abstractions.IStreamQueryHandler`2");

        Command     = compilation.GetTypeByMetadataName("Vitreous.Abstractions.ICommand`1");
        CommandVoid = compilation.GetTypeByMetadataName("Vitreous.Abstractions.ICommand");
        Query       = compilation.GetTypeByMetadataName("Vitreous.Abstractions.IQuery`1");
        StreamQuery = compilation.GetTypeByMetadataName("Vitreous.Abstractions.IStreamQuery`1");

        Notification                 = compilation.GetTypeByMetadataName("Vitreous.Abstractions.INotification");
        Unit                         = compilation.GetTypeByMetadataName("Vitreous.Unit");
        PipelineBehavior             = compilation.GetTypeByMetadataName("Vitreous.Abstractions.IPipelineBehavior`2");
        StreamPipelineBehavior       = compilation.GetTypeByMetadataName("Vitreous.Abstractions.IStreamPipelineBehavior`2");
        NotificationPipelineBehavior = compilation.GetTypeByMetadataName("Vitreous.Abstractions.INotificationPipelineBehavior`1");

        EnumeratorCancellationAttribute =
            compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.EnumeratorCancellationAttribute");
        CancellationToken = compilation.GetTypeByMetadataName("System.Threading.CancellationToken");

        // Optional core APIs. The generator may be newer than the referenced Vitreous, so
        // generated code only calls what this compilation actually has.
        DispatchTelemetry = compilation.GetTypeByMetadataName("Vitreous.Internal.DispatchTelemetry");
        HasAddVitreousGenerated = compilation
            .GetTypeByMetadataName("Vitreous.VitreousServiceCollectionExtensions")?
            .GetMembers("AddVitreousGenerated").Length > 0;
        GeneratedBehaviors = compilation.GetTypeByMetadataName("Vitreous.Internal.GeneratedBehaviors");

        // Vitreous.Agents (0.9.0+): [AgentTool] messages, registered with their doc comments.
        AgentToolAttribute  = compilation.GetTypeByMetadataName(AgentTools.AttributeMetadataName);
        GeneratedAgentTools = compilation.GetTypeByMetadataName("Vitreous.Agents.Internal.GeneratedAgentTools");
        DescriptionAttribute = compilation.GetTypeByMetadataName("System.ComponentModel.DescriptionAttribute");
        JsonIgnoreAttribute  = compilation.GetTypeByMetadataName("System.Text.Json.Serialization.JsonIgnoreAttribute");
        Dictionary           = compilation.GetTypeByMetadataName("System.Collections.Generic.IDictionary`2");
        ReadOnlyDictionary   = compilation.GetTypeByMetadataName("System.Collections.Generic.IReadOnlyDictionary`2");
        Enumerable           = compilation.GetTypeByMetadataName("System.Collections.Generic.IEnumerable`1");
        CompilationAssembly  = compilation.Assembly;
    }

    // Handler interfaces
    public INamedTypeSymbol? CommandHandlerWithResult { get; }
    public INamedTypeSymbol? CommandHandlerVoid { get; }
    public INamedTypeSymbol? QueryHandler { get; }
    public INamedTypeSymbol? NotificationHandler { get; }
    public INamedTypeSymbol? StreamQueryHandler { get; }

    // Message interfaces (VIT001)
    public INamedTypeSymbol? Command { get; }
    public INamedTypeSymbol? CommandVoid { get; }
    public INamedTypeSymbol? Query { get; }
    public INamedTypeSymbol? StreamQuery { get; }

    // Closing open-generic behaviors
    public INamedTypeSymbol? Notification { get; }
    public INamedTypeSymbol? Unit { get; }
    public INamedTypeSymbol? PipelineBehavior { get; }
    public INamedTypeSymbol? StreamPipelineBehavior { get; }
    public INamedTypeSymbol? NotificationPipelineBehavior { get; }

    // VIT003
    public INamedTypeSymbol? EnumeratorCancellationAttribute { get; }
    public INamedTypeSymbol? CancellationToken { get; }

    // Vitreous 0.4.0+: OpenTelemetry spans and metrics around generated dispatch
    public INamedTypeSymbol? DispatchTelemetry { get; }

    // Vitreous 0.4.0+: core registration without the reflection-based sender (trimming/AOT)
    public bool HasAddVitreousGenerated { get; }

    // Vitreous 0.4.0+: closed registrations for open-generic behaviors (Native AOT)
    public INamedTypeSymbol? GeneratedBehaviors { get; }

    // Vitreous.Agents 0.9.0+: agent tools
    public INamedTypeSymbol? AgentToolAttribute { get; }
    public INamedTypeSymbol? GeneratedAgentTools { get; }
    public INamedTypeSymbol? DescriptionAttribute { get; }
    public INamedTypeSymbol? JsonIgnoreAttribute { get; }
    public INamedTypeSymbol? Dictionary { get; }
    public INamedTypeSymbol? ReadOnlyDictionary { get; }
    public INamedTypeSymbol? Enumerable { get; }
    public IAssemblySymbol CompilationAssembly { get; }

    /// <summary>
    /// Returns the well-known types for <paramref name="compilation"/>, or <see langword="null"/>
    /// when it does not reference Vitreous (nothing to generate).
    /// </summary>
    public static WellKnownTypes? Get(Compilation compilation) =>
        s_cache.GetValue(compilation, static c =>
        {
            var types = new WellKnownTypes(c);
            return types.CommandHandlerWithResult is null && types.CommandHandlerVoid is null &&
                   types.QueryHandler is null && types.NotificationHandler is null &&
                   types.StreamQueryHandler is null
                ? null
                : types;
        });
}
