using System.Buffers;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Vitreous.Agents.Internal;

/// <summary>
/// Which argument properties hold <see cref="SensitiveAttribute"/> values, found once per tool from
/// its request's <see cref="JsonTypeInfo"/> (so it also works with a source-generated context under
/// Native AOT), and how to mask them in the arguments JSON for the audit.
/// </summary>
internal sealed class SensitiveArguments
{
    private const string MaskValue = "***";

    public static readonly SensitiveArguments None = new(root: null);

    private readonly Node? _root;   // null: nothing to mask

    private SensitiveArguments(Node? root)
    {
        _root = root;
    }

    public static SensitiveArguments For(JsonTypeInfo requestInfo) =>
        new(Build(requestInfo, new HashSet<Type>()));

    /// <summary>The arguments JSON with every sensitive value replaced by <c>"***"</c>.</summary>
    public JsonElement Mask(ReadOnlyMemory<byte> json)
    {
        if (json.IsEmpty)
            return Parse("{}"u8.ToArray());

        if (_root is null)
            return Parse(json);

        var node = JsonNode.Parse(json.Span);
        Apply(node, _root);

        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            if (node is null) writer.WriteNullValue();
            else node.WriteTo(writer);
        }
        return Parse(buffer.WrittenMemory);
    }

    private static JsonElement Parse(ReadOnlyMemory<byte> json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static void Apply(JsonNode? node, Node plan)
    {
        switch (node)
        {
            case JsonObject obj when plan.Properties is not null:
                // Arguments are read case-insensitively, so match the names the same way.
                foreach (var (name, value) in obj.ToArray())
                {
                    if (!plan.Properties.TryGetValue(name, out var child))
                        continue;

                    if (child.IsSensitive)
                        obj[name] = MaskValue;
                    else
                        Apply(value, child);
                }
                break;

            case JsonObject obj when plan.Values is not null:   // a dictionary
                foreach (var (name, value) in obj.ToArray())
                {
                    if (plan.Values.IsSensitive) obj[name] = MaskValue;
                    else Apply(value, plan.Values);
                }
                break;

            case JsonArray array when plan.Values is not null:
                for (var i = 0; i < array.Count; i++)
                {
                    if (plan.Values.IsSensitive) array[i] = MaskValue;
                    else Apply(array[i], plan.Values);
                }
                break;
        }
    }

    // The plan for one type, or null when nothing in it (or below it) is sensitive.
    private static Node? Build(JsonTypeInfo info, HashSet<Type> visiting)
    {
        if (!visiting.Add(info.Type))
            return null;   // a recursive type: its sensitive members are already in the plan above

        try
        {
            switch (info.Kind)
            {
                case JsonTypeInfoKind.Object:
                    Dictionary<string, Node>? properties = null;
                    foreach (var property in info.Properties)
                    {
                        var child = IsSensitive(property)
                            ? Node.Sensitive
                            : TypeInfo(info.Options, property.PropertyType) is { } propertyInfo ? Build(propertyInfo, visiting) : null;

                        if (child is not null)
                            (properties ??= new(StringComparer.OrdinalIgnoreCase))[property.Name] = child;
                    }
                    return properties is null ? null : new Node(properties, values: null);

                case JsonTypeInfoKind.Enumerable or JsonTypeInfoKind.Dictionary
                    when info.ElementType is { } elementType && TypeInfo(info.Options, elementType) is { } elementInfo:
                    return Build(elementInfo, visiting) is { } element ? new Node(properties: null, element) : null;

                default:
                    return null;
            }
        }
        finally
        {
            visiting.Remove(info.Type);
        }
    }

    private static bool IsSensitive(JsonPropertyInfo property) =>
        property.AttributeProvider?.IsDefined(typeof(SensitiveAttribute), inherit: true) == true ||
        // [Sensitive] on a record's positional parameter is on the parameter, not the property.
        property.AssociatedParameter?.AttributeProvider?.IsDefined(typeof(SensitiveAttribute), inherit: true) == true;

    private static JsonTypeInfo? TypeInfo(JsonSerializerOptions options, Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(object))
            return null;

        try
        {
            return options.GetTypeInfo(type);
        }
        catch (NotSupportedException)
        {
            return null;   // not in the source-generated context: binding fails first anyway
        }
    }

    private sealed class Node(Dictionary<string, Node>? properties, Node? values)
    {
        public static readonly Node Sensitive = new(null, null) { IsSensitive = true };

        public bool IsSensitive { get; private init; }

        public Dictionary<string, Node>? Properties { get; } = properties;

        public Node? Values { get; } = values;   // array items or dictionary values
    }
}
