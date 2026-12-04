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

    public abstract VitreousAgentTool CreateTool(VitreousAgentToolDescriptor descriptor, AgentToolRuntime runtime, ToolBudget? budget);
}

/// <summary>What every tool needs at call time.</summary>
internal sealed record AgentToolRuntime(
    IServiceScopeFactory ScopeFactory,
    JsonSerializerOptions SerializerOptions,
    TimeProvider TimeProvider,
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

    public override VitreousAgentTool CreateTool(VitreousAgentToolDescriptor descriptor, AgentToolRuntime runtime, ToolBudget? budget) =>
        new Tool(descriptor, runtime, budget, send);

    private sealed class Tool : VitreousAgentTool
    {
        private readonly AgentToolRuntime _runtime;
        private readonly ToolBudget? _budget;
        private readonly Func<ISender, TRequest, CancellationToken, ValueTask<Result<TResult>>> _send;
        private readonly JsonTypeInfo<TRequest> _requestInfo;
        private readonly JsonTypeInfo<TResult>? _resultInfo; // null for Unit, which is written as {"ok":true}
        private SensitiveArguments? _sensitive;

        public Tool(
            VitreousAgentToolDescriptor descriptor,
            AgentToolRuntime runtime,
            ToolBudget? budget,
            Func<ISender, TRequest, CancellationToken, ValueTask<Result<TResult>>> send)
            : base(descriptor, runtime.SerializerOptions)
        {
            _runtime     = runtime;
            _budget      = budget;
            _send        = send;
            _requestInfo = ToolSchema.GetTypeInfo<TRequest>(runtime.SerializerOptions);
            _resultInfo  = typeof(TResult) == typeof(Unit) ? null : ToolSchema.GetTypeInfo<TResult>(runtime.SerializerOptions);
        }

        // Built on the tool's first audited call; the masked arguments themselves are only built when a sink reads them.
        private SensitiveArguments Sensitive => _sensitive ??= SensitiveArguments.For(_requestInfo);

        public override JsonElement MaskArguments(IEnumerable<KeyValuePair<string, object?>>? arguments) =>
            Sensitive.Mask(ArgumentBinder.Write(arguments, _runtime.SerializerOptions));

        protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken) =>
            await RunAsync(arguments, dryRun: false, cancellationToken).ConfigureAwait(false);

        internal override async ValueTask<JsonElement> RunAsync(AIFunctionArguments arguments, bool dryRun, CancellationToken cancellationToken)
        {
            var time      = _runtime.TimeProvider;
            var startedAt = time.GetUtcNow();
            var started   = time.GetTimestamp();
            var call      = CreateCall(arguments, dryRun);
            var activity  = AgentToolTelemetry.Start(Descriptor, call);

            await using var scope = _runtime.ScopeFactory.CreateAsyncScope();

            var argumentsJson = ReadOnlyMemory<byte>.Empty;
            var annotations   = new PipelineAnnotations();
            JsonElement output;
            AgentToolOutcome outcome;
            string? errorCode = null;

            var previousCall        = AgentToolCall.Current;
            var previousAnnotations = VitreousContext.Current;
            try
            {
                argumentsJson = ArgumentBinder.Write(arguments, _runtime.SerializerOptions);

                if (!dryRun && _budget?.TryConsume(call.RunId) is { } overBudget)
                {
                    (output, outcome, errorCode) = (ToolOutput.Failure(overBudget), AgentToolOutcome.BudgetExceeded, overBudget.Code);
                }
                else if (TryBind(argumentsJson, out var request, out var invalid))
                {
                    AgentToolCall.Current   = call;
                    VitreousContext.Current = annotations;   // CachingBehavior marks a cache hit here

                    var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                    var result = await _send(sender, request, cancellationToken).ConfigureAwait(false);

                    (output, outcome, errorCode) = result.IsSuccess
                        ? (ToolOutput.Success(result.Value, _resultInfo!), AgentToolOutcome.Succeeded, (string?)null)
                        : (ToolOutput.Failure(result.Error), AgentToolOutcome.Failed, result.Error.Code);
                }
                else
                {
                    (output, outcome, errorCode) = (invalid, AgentToolOutcome.InvalidArguments, "VALIDATION");
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                AgentToolCall.Current   = previousCall;
                VitreousContext.Current = previousAnnotations;
                AgentToolTelemetry.Stop(activity, Descriptor, AgentToolOutcome.Canceled, null, isCacheHit: false);
                await AuditAsync(scope, call, argumentsJson, AgentToolOutcome.Canceled, null, startedAt, started, annotations).ConfigureAwait(false);
                throw;
            }
            catch (JsonException ex) // an argument value the host passed that cannot be written as JSON
            {
                (output, outcome, errorCode) = (ToolOutput.InvalidArguments(ex), AgentToolOutcome.InvalidArguments, "VALIDATION");
            }
            catch (Exception ex)
            {
                AgentToolLog.ToolFailed(_runtime.Logger, Name, ex);
                (output, outcome, errorCode) = (ToolOutput.Unexpected(), AgentToolOutcome.Faulted, "INTERNAL");
            }
            finally
            {
                AgentToolCall.Current   = previousCall;
                VitreousContext.Current = previousAnnotations;
            }

            AgentToolTelemetry.Stop(activity, Descriptor, outcome, errorCode, outcome == AgentToolOutcome.Succeeded && annotations.IsCacheHit);
            await AuditAsync(scope, call, argumentsJson, outcome, errorCode, startedAt, started, annotations).ConfigureAwait(false);
            return output;
        }

        private bool TryBind(ReadOnlyMemory<byte> argumentsJson, out TRequest request, out JsonElement invalid)
        {
            try
            {
                request = ArgumentBinder.Bind(argumentsJson, _requestInfo);
                invalid = default;
                return true;
            }
            catch (JsonException ex)
            {
                request = default!;
                invalid = ToolOutput.InvalidArguments(ex);
                return false;
            }
        }

        private async ValueTask AuditAsync(
            AsyncServiceScope scope,
            AgentToolCall call,
            ReadOnlyMemory<byte> argumentsJson,
            AgentToolOutcome outcome,
            string? errorCode,
            DateTimeOffset startedAt,
            long started,
            PipelineAnnotations annotations)
        {
            var duration = _runtime.TimeProvider.GetElapsedTime(started);

            AgentToolAuditEntry? entry = null;
            foreach (var sink in scope.ServiceProvider.GetServices<IAgentToolAuditSink>())
            {
                entry ??= new AgentToolAuditEntry(
                    call, argumentsJson, Sensitive, outcome, errorCode, startedAt, duration,
                    isCacheHit: outcome == AgentToolOutcome.Succeeded && annotations.IsCacheHit);

                try
                {
                    // Not the call's token: a canceled call is still recorded.
                    await sink.WriteAsync(entry, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    AgentToolLog.AuditFailed(_runtime.Logger, sink.GetType().Name, Name, ex);
                }
            }
        }

        private AgentToolCall CreateCall(AIFunctionArguments arguments, bool dryRun)
        {
            IReadOnlyDictionary<object, object?> items = arguments.Context is { Count: > 0 } context
                ? new Dictionary<object, object?>(context)
                : EmptyItems.Instance;

            var callId = items.TryGetValue(AgentToolCall.CallIdKey, out var id) ? id as string : null;
            return new AgentToolCall(Descriptor, callId, dryRun, items);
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

    [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "Agent tool {ToolName} has a per-run budget, but a call came without a run id, so it was not counted. Pass the run id in AIFunctionArguments.Context under \"{RunIdKey}\".")]
    public static partial void NoRunId(ILogger logger, string toolName, string runIdKey);

    [LoggerMessage(EventId = 4, Level = LogLevel.Error, Message = "Audit sink {SinkType} failed to record a call of agent tool {ToolName}.")]
    public static partial void AuditFailed(ILogger logger, string sinkType, string toolName, Exception exception);
}
