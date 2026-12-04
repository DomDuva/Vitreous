using System.Runtime.CompilerServices;

namespace Vitreous.AgentsTests;

/// <summary>
/// A fake model: each request is answered by <paramref name="reply"/>, which sees every message
/// so far (including tool results) and returns the next assistant message.
/// </summary>
internal sealed class ScriptedChatClient(Func<IReadOnlyList<ChatMessage>, ChatMessage> reply) : IChatClient
{
    public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var history = messages.ToList();
        Requests.Add(history);
        return Task.FromResult(new ChatResponse(reply(history)));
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

    /// <summary>An assistant message that calls one tool, with arguments as a model sends them (JSON values).</summary>
    public static ChatMessage Call(string callId, string tool, object arguments) =>
        new(ChatRole.Assistant, [new FunctionCallContent(callId, tool, Arguments(arguments))]);

    public static ChatMessage Text(string text) => new(ChatRole.Assistant, text);

    /// <summary>The tool output the model was given for <paramref name="callId"/>, if any.</summary>
    public static JsonElement? Result(IEnumerable<ChatMessage> history, string callId) =>
        history.SelectMany(m => m.Contents).OfType<FunctionResultContent>()
            .LastOrDefault(r => r.CallId == callId)?.Result switch
        {
            JsonElement element => element,
            null => null,
            var other => JsonSerializer.SerializeToElement(other, AIJsonUtilities.DefaultOptions),
        };

    private static Dictionary<string, object?> Arguments(object arguments) =>
        JsonSerializer.SerializeToElement(arguments).Deserialize<Dictionary<string, object?>>()!;
}
