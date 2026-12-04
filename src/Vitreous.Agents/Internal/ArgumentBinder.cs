using System.Buffers;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Vitreous.Agents.Internal;

/// <summary>Reads <see cref="AIFunctionArguments"/> into the tool's request type.</summary>
internal static class ArgumentBinder
{
    /// <summary>
    /// Writes the arguments as one JSON object. The same bytes are bound to the request and, masked,
    /// recorded in the audit entry.
    /// </summary>
    /// <exception cref="JsonException">An argument value cannot be written as JSON.</exception>
    public static ReadOnlyMemory<byte> Write(IEnumerable<KeyValuePair<string, object?>>? arguments, JsonSerializerOptions options)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            if (arguments is not null)
            {
                foreach (var (name, value) in arguments)
                {
                    writer.WritePropertyName(name);
                    WriteValue(writer, value, options);
                }
            }
            writer.WriteEndObject();
        }

        return buffer.WrittenMemory;
    }

    /// <exception cref="JsonException">The arguments do not fit <typeparamref name="TRequest"/>.</exception>
    public static TRequest Bind<TRequest>(ReadOnlyMemory<byte> json, JsonTypeInfo<TRequest> typeInfo) =>
        JsonSerializer.Deserialize(json.Span, typeInfo)
            ?? throw new JsonException("The arguments deserialized to null.");

    // Chat clients usually pass JsonElement values parsed from the model's JSON; anything else
    // (a host building arguments by hand) is written with the configured options.
    private static void WriteValue(Utf8JsonWriter writer, object? value, JsonSerializerOptions options)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                break;
            case JsonElement element:
                element.WriteTo(writer);
                break;
            case JsonDocument document:
                document.RootElement.WriteTo(writer);
                break;
            case JsonNode node:
                node.WriteTo(writer, options);
                break;
            case string text:
                writer.WriteStringValue(text);
                break;
            case bool flag:
                writer.WriteBooleanValue(flag);
                break;
            default:
                JsonSerializer.Serialize(writer, value, options.GetTypeInfo(value.GetType()));
                break;
        }
    }
}
