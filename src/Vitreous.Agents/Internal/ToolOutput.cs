using System.Buffers;
using System.Text.Json.Serialization.Metadata;

namespace Vitreous.Agents.Internal;

/// <summary>
/// Turns a <see cref="Result{T}"/> into the JSON the model reads. Failures are tool output, never
/// exceptions, so the agent loop goes on and the model can react to the error.
/// </summary>
internal static class ToolOutput
{
    private const string UnexpectedMessage =
        "The tool failed with an unexpected error. Do not retry with the same arguments.";

    private static readonly JsonElement _ok = Write(static w =>
    {
        w.WriteStartObject();
        w.WriteBoolean("ok", true);
        w.WriteEndObject();
    });

    // Written through our own (compact) writer, so WriteIndented in the options cannot spend the
    // model's tokens on whitespace.
    public static JsonElement Success<TResult>(TResult value, JsonTypeInfo<TResult> typeInfo) =>
        typeof(TResult) == typeof(Unit)
            ? _ok
            : Write(w => JsonSerializer.Serialize(w, value, typeInfo));

    // { "error": "<code>", "message": "...", "failures": { "field": ["..."] } }
    // Only validation failures are copied from Extensions: other extension values can be any
    // object, may not be serializable here, and may hold details the model should not see.
    public static JsonElement Failure(Error error) => Write(w =>
    {
        w.WriteStartObject();
        w.WriteString("error", error.Code);
        w.WriteString("message", error.Message);

        if (error.Extensions is not null
            && error.Extensions.TryGetValue("failures", out var value)
            && value is IReadOnlyDictionary<string, string[]> failures)
        {
            w.WriteStartObject("failures");
            foreach (var (field, messages) in failures)
            {
                w.WriteStartArray(field);
                foreach (var message in messages)
                    w.WriteStringValue(message);
                w.WriteEndArray();
            }
            w.WriteEndObject();
        }

        w.WriteEndObject();
    });

    // Arguments that do not fit the request type. The message helps the model fix its call.
    public static JsonElement InvalidArguments(JsonException exception) => Failure(
        Error.Validation("The arguments do not match the tool's parameters: " + exception.Message));

    // A thrown exception. Its message and stack trace stay in the logs: they can hold secrets
    // or internal details that must not reach a third-party model.
    public static JsonElement Unexpected() => Failure(Error.Internal(UnexpectedMessage));

    private static JsonElement Write(Action<Utf8JsonWriter> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
            write(writer);

        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return document.RootElement.Clone();
    }
}
