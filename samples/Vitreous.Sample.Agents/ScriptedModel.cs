using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Vitreous.Sample.Agents;

/// <summary>
/// A stand-in for a real model, so the sample runs offline: it looks up the order, cancels it, and
/// reports what happened. Swap in any <see cref="IChatClient"/> (OpenAI, Azure, Ollama, ...).
/// </summary>
internal sealed class ScriptedModel : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var results = messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>().ToDictionary(r => r.CallId);

        var reply = results.TryGetValue("cancel-1", out var cancelled)
            ? Text(Output(cancelled).TryGetProperty("ok", out _) ? "Order SO-1001 is cancelled and refunded." : "I could not cancel SO-1001.")
            : results.TryGetValue("get-1", out var order)
                ? Output(order).GetProperty("status").GetString() == "Open"
                    ? Call("cancel-1", "cancel_order", """{"number":"SO-1001","reason":"customer changed their mind"}""")
                    : Text("SO-1001 is not open.")
                : Call("get-1", "get_order", """{"number":"SO-1001"}""");

        return Task.FromResult(new ChatResponse(reply));
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var response = await GetResponseAsync(messages, options, cancellationToken);
        foreach (var update in response.ToChatResponseUpdates())
            yield return update;
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }

    private static ChatMessage Text(string text) => new(ChatRole.Assistant, text);

    // Arguments arrive as JSON values, as when a chat client parses a real model's tool call.
    private static ChatMessage Call(string callId, string tool, string json)
    {
        using var document = JsonDocument.Parse(json);
        var arguments = document.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone());
        return new ChatMessage(ChatRole.Assistant, [new FunctionCallContent(callId, tool, arguments)]);
    }

    private static JsonElement Output(FunctionResultContent result) =>
        result.Result as JsonElement? ?? throw new InvalidOperationException($"Tool output of {result.CallId} is not JSON.");
}
