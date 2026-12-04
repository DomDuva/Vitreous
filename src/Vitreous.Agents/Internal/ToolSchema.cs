using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Vitreous.Agents.Internal;

internal static class ToolSchema
{
    /// <summary>
    /// The argument schema of <paramref name="requestType"/>, with descriptions from
    /// <see cref="System.ComponentModel.DescriptionAttribute"/> or, failing that, the doc comments
    /// the source generator read (<paramref name="docs"/>) or the XML documentation file.
    /// </summary>
    public static JsonElement Create(Type requestType, JsonSerializerOptions options, GeneratedAgentToolDocs? docs = null)
    {
        if (options.TypeInfoResolver is null)
            UseReflectionResolver(options, requestType);

        try
        {
            return AIJsonUtilities.CreateJsonSchema(
                requestType,
                serializerOptions: options,
                inferenceOptions: new AIJsonSchemaCreateOptions
                {
                    TransformSchemaNode = (context, schema) => AddDocDescription(context, schema, docs),
                });
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidOperationException(NoContractMessage(requestType), ex);
        }
    }

    /// <summary>
    /// The tool description: the attribute, else [Description], else the XML summary (read at build
    /// time by the source generator, else from the XML documentation file).
    /// </summary>
    public static string Description(Type requestType, AgentToolAttribute attribute, GeneratedAgentToolDocs? docs = null) =>
        attribute.Description
        ?? requestType.GetCustomAttribute<System.ComponentModel.DescriptionAttribute>()?.Description
        ?? docs?.Summary
        ?? XmlDocumentation.ForType(requestType)
        ?? "";

    private static JsonNode AddDocDescription(AIJsonSchemaCreateContext context, JsonNode schema, GeneratedAgentToolDocs? docs)
    {
        if (schema is JsonObject node
            && !node.ContainsKey("description")
            && context.PropertyInfo is { } property
            && context.DeclaringType is { } declaringType
            && MemberName(property) is { } name
            && (docs?.ForProperty(declaringType, name) ?? XmlDocumentation.ForProperty(declaringType, name)) is { } description)
        {
            node["description"] = description;
        }

        return schema;
    }

    // The CLR member behind a JSON property (its JSON name can differ).
    private static string? MemberName(JsonPropertyInfo property) =>
        property.AttributeProvider is MemberInfo member ? member.Name : null;

    /// <summary>
    /// The JSON contract for <typeparamref name="T"/>. Without a resolver this falls back to
    /// reflection like <see cref="JsonSerializer"/> does, and explains what to configure when
    /// reflection is off (trimmed and Native AOT apps).
    /// </summary>
    public static JsonTypeInfo<T> GetTypeInfo<T>(JsonSerializerOptions options)
    {
        if (options.TypeInfoResolver is null)
            UseReflectionResolver(options, typeof(T));

        try
        {
            return (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T));
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidOperationException(NoContractMessage(typeof(T)), ex);
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Only reached when reflection-based JSON is enabled.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Only reached when reflection-based JSON is enabled.")]
    private static void UseReflectionResolver(JsonSerializerOptions options, Type type)
    {
        if (!JsonSerializer.IsReflectionEnabledByDefault)
            throw new InvalidOperationException(NoContractMessage(type));

        options.MakeReadOnly(populateMissingResolver: true);
    }

    private static string NoContractMessage(Type type) =>
        "Vitreous.Agents cannot serialize '" + type + "': its JSON contract is not available, " +
        "which happens when reflection-based JSON is disabled (trimming or Native AOT). Set " +
        "VitreousAgentToolOptions.JsonSerializerOptions to options whose TypeInfoResolver includes " +
        "a JsonSerializerContext with this type, for example JsonTypeInfoResolver.Combine(" +
        "AppJsonContext.Default, AIJsonUtilities.DefaultOptions.TypeInfoResolver).";
}
