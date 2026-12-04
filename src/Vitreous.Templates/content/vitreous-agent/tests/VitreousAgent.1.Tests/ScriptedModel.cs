using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace VitreousAgent._1.Tests;

/// <summary>
/// A stand-in for a real model, so the tests run offline: each request is answered by
/// <paramref name="reply"/>, which sees every message so far (including tool results).
/// </summary>
internal sealed class ScriptedModel(Func<IReadOnlyList<ChatMessage>, ChatMessage> reply) : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ChatResponse(reply(messages.ToList())));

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

    /// <summary>An assistant message that calls one tool, with the arguments as a model sends them (JSON values).</summary>
    public static ChatMessage Call(string callId, string tool, string json)
    {
        using var document = JsonDocument.Parse(json);
        var arguments = document.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone());
        return new ChatMessage(ChatRole.Assistant, [new FunctionCallContent(callId, tool, arguments)]);
    }

    public static ChatMessage Text(string text) => new(ChatRole.Assistant, text);

    /// <summary>The tool output the model got for <paramref name="callId"/>, if it got one.</summary>
    public static JsonElement? Result(IEnumerable<ChatMessage> history, string callId) =>
        history.SelectMany(m => m.Contents).OfType<FunctionResultContent>().LastOrDefault(r => r.CallId == callId)?.Result as JsonElement?;
}
