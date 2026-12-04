namespace Vitreous.Agents.Mcp.Internal;

/// <summary>One Vitreous agent tool served over MCP.</summary>
internal sealed class VitreousMcpServerTool : McpServerTool
{
    private const string ApproveField = "approve";

    private readonly VitreousAgentTool _tool;
    private readonly IVitreousAgentTools _tools;
    private readonly McpApprovalMode _approvalMode;

    public VitreousMcpServerTool(VitreousAgentTool tool, IVitreousAgentTools tools, McpApprovalMode approvalMode)
    {
        _tool         = tool;
        _tools        = tools;
        _approvalMode = approvalMode;

        var risk = tool.Descriptor.Risk;
        ProtocolTool = new Tool
        {
            Name        = tool.Name,
            Description = tool.Description,
            InputSchema = tool.JsonSchema,
            Annotations = new ToolAnnotations
            {
                ReadOnlyHint    = risk == ToolRisk.Read,
                DestructiveHint = risk == ToolRisk.Destructive,
            },
        };
    }

    public override Tool ProtocolTool { get; }

    public override IReadOnlyList<object> Metadata => [];

    public override async ValueTask<CallToolResult> InvokeAsync(
        RequestContext<CallToolRequestParams> request,
        CancellationToken cancellationToken = default)
    {
        var server    = request.Server;
        var arguments = ToArguments(request.Params?.Arguments);
        var context   = new Dictionary<object, object?>
        {
            [AgentToolCall.CallIdKey] = request.JsonRpcRequest.Id.ToString(),
        };
        context[AgentToolCall.RunIdKey] = RunId(server);

        if (_tool.Descriptor.RequiresApproval && _approvalMode == McpApprovalMode.Elicit)
        {
            var refusal = await ApproveAsync(server, arguments, context, cancellationToken).ConfigureAwait(false);
            if (refusal is not null)
                return refusal;
        }

        // The VitreousAgentTool itself, not its ApprovalRequiredAIFunction wrapper: approval is handled above.
        var output = await _tool.InvokeAsync(new AIFunctionArguments(arguments) { Context = context }, cancellationToken).ConfigureAwait(false);
        var json = (JsonElement)output!;   // a Vitreous agent tool always returns its output as JSON
        return Result(json, IsError(json));
    }

    // Null when approved; otherwise the result that tells the model why the call did not run.
    private async ValueTask<CallToolResult?> ApproveAsync(
        McpServer server,
        Dictionary<string, object?> arguments,
        Dictionary<object, object?> context,
        CancellationToken cancellationToken)
    {
        if (server.ClientCapabilities?.Elicitation?.Form is null)
        {
            return Error("APPROVAL_REQUIRED",
                $"{_tool.Name} needs the user's approval, but this MCP client cannot ask for it (no elicitation support). " +
                "Do not retry; tell the user the call needs approval.");
        }

        var message = $"Approve {_tool.Name} ({_tool.Descriptor.Risk.ToString().ToLowerInvariant()})?\n" +
                      $"Arguments: {_tool.MaskArguments(arguments).GetRawText()}";

        if (_tool.Descriptor.SupportsDryRun)
        {
            var callId  = (string)context[AgentToolCall.CallIdKey]!;
            var preview = await _tools.PreviewAsync(new FunctionCallContent(callId, _tool.Name, arguments), context, cancellationToken).ConfigureAwait(false);
            if (preview is { } shown)
                message += $"\nPreview: {(shown.ValueKind == JsonValueKind.String ? shown.GetString() : shown.GetRawText())}";
        }

        ElicitResult answer;
        try
        {
            answer = await server.ElicitAsync(new ElicitRequestParams
            {
                Message = message,
                RequestedSchema = new ElicitRequestParams.RequestSchema
                {
                    Properties = new Dictionary<string, ElicitRequestParams.PrimitiveSchemaDefinition>
                    {
                        [ApproveField] = new ElicitRequestParams.BooleanSchema
                        {
                            Title       = "Approve",
                            Description = $"Run {_tool.Name} with these arguments.",
                            Default     = false,
                        },
                    },
                    Required = [ApproveField],
                },
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException) // stateless sessions cannot send requests to the client
        {
            return Error("APPROVAL_REQUIRED",
                $"{_tool.Name} needs the user's approval, but this MCP session cannot ask for it. " +
                "Do not retry; tell the user the call needs approval.");
        }

        var approved = answer.IsAccepted
            && answer.Content is { } content
            && content.TryGetValue(ApproveField, out var value)
            && value.ValueKind == JsonValueKind.True;

        return approved
            ? null
            : Error("APPROVAL_DENIED", "The user did not approve the call. Do not retry it unless the user asks you to.");
    }

    // The run id is the MCP session id. Stdio and in-memory sessions have none, so each session
    // gets its own id, kept with its options (the McpServer in a request context can be a wrapper
    // made for that request), which keeps per-run budgets working there too.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<McpServerOptions, string> s_runIds = new();

    private static string RunId(McpServer server) =>
        server.SessionId ?? s_runIds.GetValue(server.ServerOptions, static _ => Guid.NewGuid().ToString("n"));

    private static Dictionary<string, object?> ToArguments(IDictionary<string, JsonElement>? arguments)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (arguments is not null)
        {
            foreach (var (name, value) in arguments)
                result[name] = value;
        }
        return result;
    }

    // Tool output for a failure is {"error": code, "message": ..., "failures"?: {...}}.
    private static bool IsError(JsonElement output)
    {
        if (output.ValueKind != JsonValueKind.Object
            || !output.TryGetProperty("error", out var code) || code.ValueKind != JsonValueKind.String
            || !output.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        foreach (var property in output.EnumerateObject())
        {
            if (property.Name is not ("error" or "message" or "failures"))
                return false;
        }
        return true;
    }

    private static CallToolResult Error(string code, string message)
    {
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("error", code);
            writer.WriteString("message", message);
            writer.WriteEndObject();
        }
        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return Result(document.RootElement.Clone(), isError: true);
    }

    private static CallToolResult Result(JsonElement json, bool isError) => new()
    {
        Content = [new TextContentBlock { Text = json.GetRawText() }],
        IsError = isError,
    };
}

internal static partial class McpLog
{
    [LoggerMessage(EventId = 20, Level = LogLevel.Warning, Message = "Destructive agent tools are served over MCP without server-side approval (McpApprovalMode.TrustClient): {ToolNames}. The MCP client must confirm each call.")]
    public static partial void TrustedDestructive(ILogger logger, string toolNames);
}
