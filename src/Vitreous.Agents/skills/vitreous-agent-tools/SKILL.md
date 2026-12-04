---
name: vitreous-agent-tools
description: Designing AI agent tools with Vitreous.Agents, where commands and queries marked [AgentTool] become tools for Microsoft Agent Framework, any IChatClient or MCP - tool names and descriptions written as prompts, argument records the model can fill, risk levels and approval, errors the model can recover from, [Sensitive] arguments, dry runs, budgets and tests. Use it when adding, reviewing or changing an agent tool, exposing an application's operations to an agent or an MCP client, or wiring Vitreous.Agents into a host.
---

# Agent tools with Vitreous

An agent picks a tool from its name and description, fills the arguments from the JSON schema, and reads the output to decide what to do next. It never sees your code. Everything below is about what the model sees: the name, the description, the schema, the risk and the output.

A tool is a normal Vitreous command or query with `[AgentTool]`. The handler is the same one an HTTP endpoint calls, so validation, caching and tracing behaviors run for the agent too.

## Pick the operations

- Expose tasks the agent needs, not your whole API. A dozen well-described tools beat fifty CRUD tools: every tool's description is sent to the model on every turn.
- One tool per intent: `cancel_order`, not `update_order` with a `status` field the model can set to anything.
- Reads are queries (`IQuery<T>`), changes are commands. Give the agent a way to find what it needs to act on (`search_orders` before `cancel_order`).
- Never take the caller's identity, tenant or permissions as an argument: the model can put anything there. Read them from DI (the current user service) or from `AgentToolCall.Current.Items`, which the host fills.

## Name and describe it for the model

```csharp
/// <summary>
/// Cancels an open order and refunds the customer in full. Use it only when the customer asked to
/// cancel. Orders that have shipped can't be cancelled: tell the user to start a return instead.
/// </summary>
/// <param name="OrderNumber">The order number, like SO-1001. Find it with search_orders.</param>
/// <param name="Reason">Why the customer cancels, in their words.</param>
[AgentTool(Risk = ToolRisk.Write, SupportsDryRun = true, Tags = ["orders"])]
public sealed record CancelOrderCommand(string OrderNumber, [Sensitive] string Reason) : ICommand<CancellationReceipt>;
```

- **Name**: `verb_noun` in snake_case. The default comes from the type (`CancelOrderCommand` becomes `cancel_order`). Prefix a domain when the agent has many tools (`k8s_restart_deployment`). 1 to 64 letters, digits, `_` or `-`, unique across the app (`VIT005`, `VIT006`).
- **Description** (the `<summary>`): what it does, when to use it, when not to, and what to do instead. Mention the tool that comes before it. It is a prompt, so write it like one; `VIT007` warns when it is missing.
- **Arguments** (`<param>` tags or property summaries): the format and an example (`like SO-1001`), the unit (`in euros`, `in minutes`), and where to find the value.

## Arguments the model can fill

- A flat record of primitives, enums and small nested records. Enums for closed sets: the schema lists the values.
- Required arguments are positional parameters without a default. Optional ones need a default: `int Limit = 20`, `TicketStatus? Status = null`. A nullable parameter **without** `= null` is still required in the schema, so a model that leaves it out gets a `VALIDATION` error.
- No `object`, `JsonElement` or dictionaries with non-string keys (`VIT008`): the schema tells the model nothing.
- Validate in the handler or with `Vitreous.FluentValidation`, and say in the description what's allowed, so the model gets it right the first time.

## Risk and approval

| Risk | For | Approval by default |
|---|---|---|
| `Read` (default for queries) | Reads that change nothing | No |
| `Write` (default for commands) | Changes that can be undone | Yes |
| `Destructive` | Changes that can't be undone: deleting data, sending email or money, restarting production | Yes |

Set the risk the operation really has, never a lower one to skip approval. A query with a side effect (sending a notification, calling a paid API) is not `Read`. Approval-required tools reach the host as `ToolApprovalRequestContent` (Agent Framework, `FunctionInvokingChatClient`); the host answers with `request.CreateResponse(approved)`. Relax it with `options.RequireApprovalFor`; destructive tools without approval also need `AllowUnattendedDestructive = true`.

## Errors the model can recover from

The handler's `Result` becomes the tool output. Return errors, don't throw: an exception becomes a generic `INTERNAL` error with no detail (on purpose, so secrets don't leak).

```csharp
if (order is null)
    return Error.NotFound($"Order {command.OrderNumber} does not exist. Use search_orders to find the number.");
if (order.Status == OrderStatus.Shipped)
    return Error.Conflict($"Order {command.OrderNumber} has shipped and can't be cancelled. Offer a return instead.");
```

- Write the message for the model: what went wrong and what to do next.
- `Error.Validation(message, failures)` with failures keyed by argument name, so the model fixes those arguments and calls again.
- Arguments that don't fit the schema never reach the handler; the model gets a `VALIDATION` error that names the problem.

## Output

- Return a small DTO with what the agent needs for its next step, not an EF entity or a whole aggregate. Every byte is tokens.
- Lists: a `Limit` argument with a sensible default and a cap, and a `total` or `hasMore` so the model knows there is more.
- A command with no result returns `{"ok":true}`. Return a receipt (the new id, the new state) when the agent may need it next.

## Secrets: `[Sensitive]`

Mark every argument that holds a secret or personal data with `[Sensitive]`: passwords, API keys and PINs, but also a customer's email address, phone number, name or address. Put it on the record parameter or property:

```csharp
public sealed record CreateTicketCommand(string Title, [Sensitive] string CustomerEmail, Priority Priority) : ICommand<int>;
```

The audit, the developer UI and approval screens then show `"***"` instead, also inside nested records and lists, so the audit log doesn't collect personal data. It doesn't hide the value from the model, which wrote it. When you add `[AgentTool]` to an existing message, check its parameters for personal data too.

## Dry runs

Give `Write` and `Destructive` tools a dry run when a person approves them: `SupportsDryRun = true`, and the handler checks `AgentToolCall.Current` **before any side effect**:

```csharp
if (AgentToolCall.Current is { IsDryRun: true })
    return new CancellationReceipt(order.Number, Refund: order.Total, DryRun: true);
```

`IVitreousAgentTools.PreviewAsync(call)` runs it so an approval screen can show what the call would do. A handler marked `SupportsDryRun` that forgets the check runs for real during the preview.

## Budgets

Set limits for tools a looping model could overuse, and for tools in front of rate-limited or paid APIs:

```csharp
builder.Services.AddVitreousAgentTools(options =>
{
    options.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 20 };
    options.Budgets["send_invoice_email"] = new AgentToolBudget { MaxCallsPerRun = 1, MaxCallsPerMinute = 10 };
});
```

Per-run limits need a run id: give each run its tools with `tools.ForRun(runId)`.

## Wire it up

```csharp
builder.Services.AddVitreousHandlers();     // the generator also registers every [AgentTool] message
builder.Services.AddVitreousAgentTools();   // IVitreousAgentTools

var tools = app.Services.GetRequiredService<IVitreousAgentTools>();
var agentTools = tools.ForRun(runId, predicate: tool => tool.Tags.Contains("orders"));
```

- The API is experimental: add `VITAGENTS001` (and `MEAI001` for the approval types) to `<NoWarn>`.
- Read-only tools can be cached: implement `ICacheableQuery<T>` from `Vitreous.Caching`.
- Native AOT: set `options.JsonSerializerOptions` with a `JsonSerializerContext` that lists every tool's request and result type.
- MCP clients: `Vitreous.Agents.Mcp`, `builder.Services.AddMcpServer().WithStdioServerTransport().WithVitreousAgentTools()`.

## Test a tool

Call it the way an agent does, through `IVitreousAgentTools`, and assert on the JSON the model would read:

```csharp
var tools = provider.GetRequiredService<IVitreousAgentTools>();
tools.TryGetTool("cancel_order", out var tool).Should().BeTrue();

var output = (JsonElement)(await tool!.GetService<VitreousAgentTool>()!.InvokeAsync(new AIFunctionArguments(
    new Dictionary<string, object?> { ["orderNumber"] = "SO-9", ["reason"] = "changed my mind" })))!;

output.GetProperty("error").GetString().Should().Be("NOT_FOUND");
```

Also check the descriptor: `tools.Descriptors` has each tool's name, description, risk and JSON schema, so a test can catch a missing description or a wrong risk.
