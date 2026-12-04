using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Vitreous.SourceGeneration;

/// <summary>How a registrable agent tool sends its message.</summary>
internal enum AgentToolKind
{
    Command,      // ICommand<TResult>
    VoidCommand,  // ICommand
    Query,        // IQuery<TResult>
}

/// <summary>
/// A type marked <c>[AgentTool]</c> (Vitreous.Agents): its tool name, how to register it, and the
/// doc comments the runtime turns into the tool and parameter descriptions.
/// </summary>
internal sealed record AgentToolInfo(
    string MessageFullName,
    AgentToolKind? Kind,                          // null when the type cannot be a tool (VIT004)
    string? ResultFullName,                       // null for ICommand (void)
    string Name,
    bool HasValidName,                            // VIT006 when false
    LocationInfo? Location,                       // the [AgentTool] attribute; null in referenced assemblies
    string? Summary,
    EquatableArray<PropertyDocInfo> PropertyDocs,
    EquatableArray<DiagnosticInfo> Diagnostics)   // only for tools declared in source
{
    public bool CanRegister => Kind is not null && HasValidName;
}

/// <summary>The description of one property, keyed like the runtime looks it up.</summary>
internal sealed record PropertyDocInfo(string DeclaringTypeFullName, string Name, string Description);

/// <summary>
/// Discovers <c>[AgentTool]</c> messages and emits their registration. The JSON schema itself is
/// still built at runtime by Microsoft.Extensions.AI from the app's serializer options (which is
/// AOT-safe), so it always matches how the arguments are read; the generator only adds what the
/// runtime cannot see without an XML documentation file: the doc comments.
/// </summary>
internal static class AgentTools
{
    public const string AttributeMetadataName = "Vitreous.Agents.AgentToolAttribute";

    // What OpenAI, Anthropic and Gemini all accept for a function name (as Vitreous.Agents checks).
    private const int MaxNameLength = 64;

    // How deep nested records are followed for descriptions and VIT008. Real tools are shallow.
    private const int MaxDepth = 8;

    private const string NotAMessage =
        "it must implement exactly one of ICommand, ICommand<TResult> or IQuery<TResult> " +
        "(notifications and stream queries cannot be agent tools)";

    public static AttributeData? FindAttribute(INamedTypeSymbol symbol, WellKnownTypes types) =>
        types.AgentToolAttribute is null
            ? null
            : symbol.GetAttributes().FirstOrDefault(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, types.AgentToolAttribute));

    /// <summary>A tool declared in the current compilation: diagnostics are reported for it.</summary>
    public static AgentToolInfo FromSource(INamedTypeSymbol symbol, AttributeData attribute, WellKnownTypes types, CancellationToken ct) =>
        Create(symbol, attribute, types, LocationInfo.From(attribute.ApplicationSyntaxReference?.GetSyntax(ct).GetLocation()), inSource: true, ct);

    /// <summary>
    /// A public tool in a referenced assembly. Its own project reports its problems; here an invalid
    /// one is only left out of the registration.
    /// </summary>
    public static AgentToolInfo? FromMetadata(INamedTypeSymbol symbol, WellKnownTypes types) =>
        FindAttribute(symbol, types) is { } attribute
            ? Create(symbol, attribute, types, location: null, inSource: false, CancellationToken.None)
            : null;

    private static AgentToolInfo Create(
        INamedTypeSymbol symbol,
        AttributeData attribute,
        WellKnownTypes types,
        LocationInfo? location,
        bool inSource,
        CancellationToken ct)
    {
        var fullName = VitreousGenerator.FullName(symbol);
        var diagnostics = new List<DiagnosticInfo>();

        var name = attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is string explicitName
            ? explicitName
            : NameFromType(symbol.Name);

        var (kind, result, problem) = Classify(symbol, types, inSource);
        if (problem is not null && inSource)
            diagnostics.Add(new DiagnosticInfo(DiagnosticDescriptors.InvalidAgentTool.Id, location, new[] { fullName, problem }.ToEquatableArray()));

        var validName = IsValidName(name);
        if (!validName && inSource)
            diagnostics.Add(new DiagnosticInfo(DiagnosticDescriptors.InvalidAgentToolName.Id, location, new[] { name, fullName }.ToEquatableArray()));

        string? summary = null;
        var propertyDocs = new List<PropertyDocInfo>();

        if (kind is not null)
        {
            var docs = new DocReader(ct);
            summary = Text(docs.Get(symbol)?.Element("summary"));

            if (inSource && !HasDescription(symbol, attribute, types, summary))
                diagnostics.Add(new DiagnosticInfo(DiagnosticDescriptors.AgentToolWithoutDescription.Id, location, new[] { name, fullName }.ToEquatableArray()));

            WalkProperties(symbol, types, docs, propertyDocs, inSource ? diagnostics : null, name, location, ct);
        }

        return new AgentToolInfo(
            fullName, kind, result, name, validName, location, summary,
            propertyDocs.ToEquatableArray(), diagnostics.ToEquatableArray());
    }

    // -------------------------------------------------------------------------
    // Kind, name and description
    // -------------------------------------------------------------------------

    private static (AgentToolKind? Kind, string? Result, string? Problem) Classify(INamedTypeSymbol symbol, WellKnownTypes types, bool inSource)
    {
        if (symbol.IsAbstract || symbol.TypeKind is not (TypeKind.Class or TypeKind.Struct))
            return (null, null, "it is abstract");
        // IsGenericType is also true for a type nested in a generic type, so check that first.
        if (symbol.ContainingType is { IsGenericType: true })
            return (null, null, "it is nested in a generic type, and a tool needs one concrete message type");
        if (symbol.IsGenericType)
            return (null, null, "it is generic, and a tool needs one concrete message type");
        if (inSource && !IsAccessible(symbol, sameAssembly: true))
            return (null, null, "it is private or protected, so the generated registration cannot reference it");

        var matches = new List<(AgentToolKind Kind, string? Result)>();
        foreach (var iface in symbol.AllInterfaces)
        {
            var original = iface.OriginalDefinition;
            if (Is(original, types.Command))
                matches.Add((AgentToolKind.Command, VitreousGenerator.FullName(iface.TypeArguments[0])));
            else if (Is(original, types.Query))
                matches.Add((AgentToolKind.Query, VitreousGenerator.FullName(iface.TypeArguments[0])));
            else if (Is(original, types.CommandVoid))
                matches.Add((AgentToolKind.VoidCommand, null));
        }

        return matches.Count == 1 ? (matches[0].Kind, matches[0].Result, null) : (null, null, NotAMessage);
    }

    private static bool HasDescription(INamedTypeSymbol symbol, AttributeData attribute, WellKnownTypes types, string? summary) =>
        summary is not null
        || attribute.NamedArguments.Any(static a => a.Key == "Description" && a.Value.Value is string { Length: > 0 })
        || HasAttribute(symbol, types.DescriptionAttribute);

    /// <summary><c>GetHTTPStatusQuery</c> → <c>get_http_status</c>, exactly as Vitreous.Agents derives it.</summary>
    internal static string NameFromType(string name)
    {
        foreach (var suffix in new[] { "Command", "Query" })
        {
            if (name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal))
            {
                name = name.Substring(0, name.Length - suffix.Length);
                break;
            }
        }

        var builder = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c) && i > 0)
            {
                var previous = name[i - 1];
                var nextIsLower = i + 1 < name.Length && char.IsLower(name[i + 1]);
                if (char.IsLower(previous) || char.IsDigit(previous) || (char.IsUpper(previous) && nextIsLower))
                    builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    private static bool IsValidName(string name)
    {
        if (name.Length is 0 or > MaxNameLength)
            return false;

        foreach (var c in name)
        {
            if (!(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-'))
                return false;
        }

        return true;
    }

    // -------------------------------------------------------------------------
    // Properties: descriptions and VIT008
    // -------------------------------------------------------------------------

    /// <summary>
    /// Follows the request's serializable properties into nested records, collecting each
    /// property's description and, for tools in source, the parameters with no usable schema.
    /// </summary>
    private static void WalkProperties(
        INamedTypeSymbol root,
        WellKnownTypes types,
        DocReader docs,
        List<PropertyDocInfo> propertyDocs,
        List<DiagnosticInfo>? diagnostics,
        string toolName,
        LocationInfo? toolLocation,
        CancellationToken ct)
    {
        var visited = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default) { root };
        var documented = new HashSet<(string, string)>();
        var queue = new Queue<(INamedTypeSymbol Type, int Depth)>();
        queue.Enqueue((root, 0));

        while (queue.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var (type, depth) = queue.Dequeue();

            foreach (var property in SerializableProperties(type, types))
            {
                if (diagnostics is not null && SchemaGap(property.Type, types, 0) is { } gap)
                {
                    var parameter = depth == 0 ? property.Name : type.Name + "." + property.Name;
                    var location = LocationInfo.From(property.Locations.FirstOrDefault(static l => l.IsInSource)) ?? toolLocation;
                    diagnostics.Add(new DiagnosticInfo(
                        DiagnosticDescriptors.AgentToolParameterWithoutSchema.Id,
                        location,
                        new[] { parameter, toolName, gap }.ToEquatableArray()));
                }

                // A [Description] wins at runtime, so the doc comment would never be read.
                var declaringType = property.ContainingType;
                if (CanReference(declaringType, types)
                    && !HasAttribute(property, types.DescriptionAttribute)
                    && PropertyDescription(property, docs) is { } description)
                {
                    var declaringName = VitreousGenerator.FullName(declaringType);
                    if (documented.Add((declaringName, property.Name)))
                        propertyDocs.Add(new PropertyDocInfo(declaringName, property.Name, description));
                }

                if (depth >= MaxDepth)
                    continue;

                foreach (var nested in ObjectTypes(property.Type, types, 0))
                {
                    if (visited.Add(nested))
                        queue.Enqueue((nested, depth + 1));
                }
            }
        }
    }

    // The properties System.Text.Json reads: public, instance, with a public getter, not [JsonIgnore]d.
    private static IEnumerable<IPropertySymbol> SerializableProperties(INamedTypeSymbol type, WellKnownTypes types)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var t = type; t is not null && t.SpecialType != SpecialType.System_Object; t = t.BaseType)
        {
            foreach (var member in t.GetMembers())
            {
                if (member is not IPropertySymbol { IsStatic: false, IsIndexer: false, DeclaredAccessibility: Accessibility.Public } property ||
                    property.GetMethod is not { DeclaredAccessibility: Accessibility.Public } ||
                    !seen.Add(property.Name) ||
                    IsJsonIgnored(property, types))
                {
                    continue;
                }

                yield return property;
            }
        }
    }

    private static bool IsJsonIgnored(IPropertySymbol property, WellKnownTypes types)
    {
        foreach (var attribute in property.GetAttributes())
        {
            if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.JsonIgnoreAttribute))
                continue;

            // [JsonIgnore] alone means Condition = Always (1); the conditional ones still serialize.
            var condition = attribute.NamedArguments.FirstOrDefault(static a => a.Key == "Condition").Value;
            return condition.Value is null || condition.Value is 1;
        }

        return false;
    }

    /// <summary>The property's <c>&lt;summary&gt;</c>, else the declaring record's <c>&lt;param&gt;</c>.</summary>
    private static string? PropertyDescription(IPropertySymbol property, DocReader docs) =>
        Text(docs.Get(property)?.Element("summary"))
        ?? Text(docs.Get(property.ContainingType)?
            .Elements("param")
            .FirstOrDefault(p => (string?)p.Attribute("name") == property.Name));

    /// <summary>
    /// The display name of <paramref name="type"/> when it gives the model no schema to follow
    /// (<c>object</c>, or a dictionary whose keys are not strings), looking through nullables and
    /// collections; otherwise <see langword="null"/>. Nested records are checked when walked.
    /// </summary>
    private static string? SchemaGap(ITypeSymbol type, WellKnownTypes types, int depth)
    {
        if (depth > MaxDepth)
            return null;

        if (type.SpecialType == SpecialType.System_Object || type.TypeKind == TypeKind.Dynamic)
            return type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

        if (type is IArrayTypeSymbol array)
            return SchemaGap(array.ElementType, types, depth + 1);

        if (type is not INamedTypeSymbol named || named.SpecialType == SpecialType.System_String)
            return null;

        if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            return SchemaGap(named.TypeArguments[0], types, depth + 1);

        if (DictionaryArguments(named, types) is { } dictionary)
        {
            return dictionary.Key.SpecialType == SpecialType.System_String
                ? SchemaGap(dictionary.Value, types, depth + 1)
                : named.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        }

        return ElementType(named, types) is { } element ? SchemaGap(element, types, depth + 1) : null;
    }

    /// <summary>The user types inside <paramref name="type"/> whose properties are part of the schema.</summary>
    private static IEnumerable<INamedTypeSymbol> ObjectTypes(ITypeSymbol type, WellKnownTypes types, int depth)
    {
        if (depth > MaxDepth)
            yield break;

        if (type is IArrayTypeSymbol array)
        {
            foreach (var t in ObjectTypes(array.ElementType, types, depth + 1))
                yield return t;
            yield break;
        }

        if (type is not INamedTypeSymbol named || named.SpecialType != SpecialType.None || named.TypeKind == TypeKind.Enum)
            yield break;

        ITypeSymbol? inner =
            named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? named.TypeArguments[0]
            : DictionaryArguments(named, types) is { } dictionary ? dictionary.Value
            : ElementType(named, types);

        if (inner is not null)
        {
            foreach (var t in ObjectTypes(inner, types, depth + 1))
                yield return t;
            yield break;
        }

        if (named.TypeKind is TypeKind.Class or TypeKind.Struct && !named.IsGenericType && !IsSystemType(named))
            yield return named;
    }

    private static (ITypeSymbol Key, ITypeSymbol Value)? DictionaryArguments(INamedTypeSymbol type, WellKnownTypes types)
    {
        foreach (var candidate in new[] { type }.Concat(type.AllInterfaces))
        {
            var original = candidate.OriginalDefinition;
            if (Is(original, types.Dictionary) || Is(original, types.ReadOnlyDictionary))
                return (candidate.TypeArguments[0], candidate.TypeArguments[1]);
        }

        return null;
    }

    private static ITypeSymbol? ElementType(INamedTypeSymbol type, WellKnownTypes types)
    {
        if (type.SpecialType == SpecialType.System_String)
            return null;

        foreach (var candidate in new[] { type }.Concat(type.AllInterfaces))
        {
            if (Is(candidate.OriginalDefinition, types.Enumerable))
                return candidate.TypeArguments[0];
        }

        return null;
    }

    private static bool IsSystemType(INamedTypeSymbol type)
    {
        var ns = type.ContainingNamespace;
        while (ns is { IsGlobalNamespace: false, ContainingNamespace.IsGlobalNamespace: false })
            ns = ns.ContainingNamespace;
        return ns is { IsGlobalNamespace: false, Name: "System" or "Microsoft" };
    }

    /// <summary>Whether generated code in this compilation can write <c>typeof(type)</c>.</summary>
    private static bool CanReference(INamedTypeSymbol type, WellKnownTypes types) =>
        IsAccessible(type, SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, types.CompilationAssembly));

    private static bool IsAccessible(INamedTypeSymbol type, bool sameAssembly)
    {
        for (INamedTypeSymbol? t = type; t is not null; t = t.ContainingType)
        {
            if (t.IsGenericType)
                return false;

            var ok = t.DeclaredAccessibility == Accessibility.Public ||
                     (sameAssembly && t.DeclaredAccessibility == Accessibility.Internal);
            if (!ok)
                return false;
        }

        return true;
    }

    // -------------------------------------------------------------------------
    // Doc comments
    // -------------------------------------------------------------------------

    /// <summary>
    /// Reads doc comments. <see cref="ISymbol.GetDocumentationCommentXml"/> is empty when the project
    /// does not set <c>GenerateDocumentationFile</c> (the compiler then does not parse them), so for
    /// symbols declared in source this falls back to the <c>///</c> lines of the declaration.
    /// </summary>
    private sealed class DocReader(CancellationToken ct)
    {
        private readonly Dictionary<ISymbol, XElement?> _cache = new(SymbolEqualityComparer.Default);

        public XElement? Get(ISymbol symbol)
        {
            if (!_cache.TryGetValue(symbol, out var element))
                _cache[symbol] = element = Read(symbol);
            return element;
        }

        private XElement? Read(ISymbol symbol)
        {
            var xml = symbol.GetDocumentationCommentXml(cancellationToken: ct);
            if (string.IsNullOrWhiteSpace(xml))
                xml = FromTrivia(symbol);
            if (string.IsNullOrWhiteSpace(xml))
                return null;

            try
            {
                return XElement.Parse(xml, LoadOptions.PreserveWhitespace);
            }
            catch (XmlException)
            {
                return null; // malformed doc comment: no description rather than a failed build
            }
        }

        private string? FromTrivia(ISymbol symbol)
        {
            foreach (var reference in symbol.DeclaringSyntaxReferences)
            {
                var lines = reference.GetSyntax(ct).GetLeadingTrivia().ToFullString()
                    .Split('\n')
                    .Select(static l => l.Trim())
                    .Where(static l => l.StartsWith("///", StringComparison.Ordinal))
                    .Select(static l => l.Substring(3))
                    .ToList();

                if (lines.Count > 0)
                    return "<member>" + string.Join("\n", lines) + "</member>";
            }

            return null;
        }
    }

    // Flattens doc XML to one line exactly as Vitreous.Agents does for the XML documentation file:
    // <see cref="T:A.B"/> becomes "B", <c>x</c> becomes "x".
    private static string? Text(XElement? element)
    {
        if (element is null)
            return null;

        var builder = new StringBuilder();
        Append(builder, element);
        var text = string.Join(" ", builder.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length == 0 ? null : text;
    }

    private static void Append(StringBuilder builder, XElement element)
    {
        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText text:
                    builder.Append(text.Value);
                    break;
                case XElement { Name.LocalName: "see" or "seealso" } see when !see.Nodes().Any():
                    var reference = (string?)see.Attribute("cref") ?? (string?)see.Attribute("langword") ?? (string?)see.Attribute("href") ?? "";
                    var colon = reference.IndexOf(':');
                    var dot = reference.LastIndexOf('.');
                    builder.Append(reference.Substring(Math.Max(colon, dot) + 1));
                    break;
                case XElement { Name.LocalName: "paramref" or "typeparamref" } paramRef:
                    builder.Append((string?)paramRef.Attribute("name"));
                    break;
                case XElement child:
                    Append(builder, child);
                    break;
            }
        }
    }

    // -------------------------------------------------------------------------
    // Emission
    // -------------------------------------------------------------------------

    /// <summary>The registration lines for <c>AddVitreousHandlers()</c>, or <see langword="null"/> when there are no tools.</summary>
    public static string? EmitRegistration(IReadOnlyList<AgentToolInfo> tools)
    {
        if (tools.Count == 0)
            return null;

        const string Api = "global::Vitreous.Agents.Internal.";
        var sb = new StringBuilder();
        sb.AppendLine("        // Agent tools: the [AgentTool] commands and queries, with the doc comments read at build time.");
        sb.AppendLine("#pragma warning disable VITAGENTS001 // Vitreous.Agents is experimental; using [AgentTool] opted in");

        foreach (var tool in tools)
        {
            var call = tool.Kind switch
            {
                AgentToolKind.Command     => $"AddCommand<{tool.MessageFullName}, {tool.ResultFullName}>",
                AgentToolKind.VoidCommand => $"AddCommand<{tool.MessageFullName}>",
                _                         => $"AddQuery<{tool.MessageFullName}, {tool.ResultFullName}>",
            };

            sb.Append("        ").Append(Api).Append("GeneratedAgentTools.").Append(call).Append("(services, ");

            if (tool.Summary is null && tool.PropertyDocs.Count == 0)
            {
                sb.AppendLine("null);");
                continue;
            }

            sb.Append("new ").Append(Api).Append("GeneratedAgentToolDocs(")
              .Append(tool.Summary is null ? "null" : SymbolDisplay.FormatLiteral(tool.Summary, quote: true)).Append(')');

            foreach (var property in tool.PropertyDocs)
            {
                sb.AppendLine();
                sb.Append("            .Property(typeof(").Append(property.DeclaringTypeFullName).Append("), ")
                  .Append(SymbolDisplay.FormatLiteral(property.Name, quote: true)).Append(", ")
                  .Append(SymbolDisplay.FormatLiteral(property.Description, quote: true)).Append(')');
            }

            sb.AppendLine(");");
        }

        sb.AppendLine("#pragma warning restore VITAGENTS001");
        return sb.ToString();
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private static bool Is(INamedTypeSymbol candidate, INamedTypeSymbol? wellKnown) =>
        wellKnown is not null && SymbolEqualityComparer.Default.Equals(candidate, wellKnown);

    private static bool HasAttribute(ISymbol symbol, INamedTypeSymbol? attributeType) =>
        attributeType is not null &&
        symbol.GetAttributes().Any(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attributeType));
}
