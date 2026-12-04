using System.Text.Json.Serialization.Metadata;

namespace Vitreous.Agents.Internal;

/// <summary>
/// One registered tool: the message type and how to send it. Registered as a singleton by the
/// <c>AddVitreousAgent*</c> methods; <see cref="VitreousAgentTools"/> turns each into a tool.
/// </summary>
internal abstract class AgentToolRegistration
{
    public abstract Type RequestType { get; }

    public abstract Type ResultType { get; }

    public abstract AgentToolKind Kind { get; }

    // Doc comments the source generator read at build time; null when registered by hand or by scanning.
    public abstract GeneratedAgentToolDocs? Docs { get; }

    public abstract VitreousAgentTool CreateTool(VitreousAgentToolDescriptor descriptor, AgentToolRuntime runtime);
}

/// <summary>What every tool needs at call time.</summary>
internal sealed record AgentToolRuntime(
    IServiceScopeFactory ScopeFactory,
    JsonSerializerOptions SerializerOptions,
    ILogger Logger);

internal sealed class AgentToolRegistration<TRequest, TResult>(
    AgentToolKind kind,
    Func<ISender, TRequest, CancellationToken, ValueTask<Result<TResult>>> send,
    GeneratedAgentToolDocs? docs)
    : AgentToolRegistration
    where TRequest : notnull
{
    public override Type RequestType => typeof(TRequest);

    public override Type ResultType => typeof(TResult);

    public override AgentToolKind Kind => kind;

    public override GeneratedAgentToolDocs? Docs => docs;

    public override VitreousAgentTool CreateTool(VitreousAgentToolDescriptor descriptor, AgentToolRuntime runtime) =>
        new Tool(descriptor, runtime, send);

    private sealed class Tool : VitreousAgentTool
    {
        private readonly AgentToolRuntime _runtime;
        private readonly Func<ISender, TRequest, CancellationToken, ValueTask<Result<TResult>>> _send;
        private readonly JsonTypeInfo<TRequest> _requestInfo;
        private readonly JsonTypeInfo<TResult>? _resultInfo; // null for Unit, which is written as {"ok":true}

        public Tool(
            VitreousAgentToolDescriptor descriptor,
            AgentToolRuntime runtime,
            Func<ISender, TRequest, CancellationToken, ValueTask<Result<TResult>>> send)
            : base(descriptor, runtime.SerializerOptions)
        {
            _runtime     = runtime;
            _send        = send;
            _requestInfo = ToolSchema.GetTypeInfo<TRequest>(runtime.SerializerOptions);
            _resultInfo  = typeof(TResult) == typeof(Unit) ? null : ToolSchema.GetTypeInfo<TResult>(runtime.SerializerOptions);
        }

        protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            var previous = AgentToolCall.Current;
            try
            {
                TRequest request;
                try
                {
                    request = ArgumentBinder.Bind(arguments, _requestInfo, _runtime.SerializerOptions);
                }
                catch (JsonException ex)
                {
                    return ToolOutput.InvalidArguments(ex);
                }

                AgentToolCall.Current = CreateCall(arguments);

                await using var scope = _runtime.ScopeFactory.CreateAsyncScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                var result = await _send(sender, request, cancellationToken).ConfigureAwait(false);

                return result.IsSuccess
                    ? ToolOutput.Success(result.Value, _resultInfo!)
                    : ToolOutput.Failure(result.Error);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                AgentToolLog.ToolFailed(_runtime.Logger, Name, ex);
                return ToolOutput.Unexpected();
            }
            finally
            {
                AgentToolCall.Current = previous;
            }
        }

        private AgentToolCall CreateCall(AIFunctionArguments arguments)
        {
            IReadOnlyDictionary<object, object?> items = arguments.Context is { Count: > 0 } context
                ? new Dictionary<object, object?>(context)
                : EmptyItems.Instance;

            var callId = items.TryGetValue(AgentToolCall.CallIdKey, out var id) ? id as string : null;
            return new AgentToolCall(Descriptor, callId, isDryRun: false, items);
        }
    }
}

internal static class EmptyItems
{
    public static readonly IReadOnlyDictionary<object, object?> Instance = new Dictionary<object, object?>();
}

internal static partial class AgentToolLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "Agent tool {ToolName} threw an exception; the model was told the tool failed.")]
    public static partial void ToolFailed(ILogger logger, string toolName, Exception exception);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Destructive agent tools run without approval (AllowUnattendedDestructive): {ToolNames}.")]
    public static partial void UnattendedDestructive(ILogger logger, string toolNames);
}
