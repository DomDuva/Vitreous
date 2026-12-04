---
title: Diagnostics
description: The build-time diagnostics VIT001 to VIT008 reported by the source generator, with the cause and the fix for each.
sidebar:
  order: 2
---

`Vitreous.SourceGeneration` reports these diagnostics while your project builds, and in your IDE as you type. They use the category `Vitreous`.

| ID | Severity | Title |
|---|---|---|
| [`VIT001`](#vit001) | Warning | No Vitreous handler found |
| [`VIT002`](#vit002) | Error | Multiple Vitreous handlers found |
| [`VIT003`](#vit003) | Warning | Missing `[EnumeratorCancellation]` on stream handler |
| [`VIT004`](#vit004) | Error | Type cannot be an agent tool |
| [`VIT005`](#vit005) | Error | Duplicate agent tool name |
| [`VIT006`](#vit006) | Error | Invalid agent tool name |
| [`VIT007`](#vit007) | Warning | Agent tool has no description |
| [`VIT008`](#vit008) | Warning | Agent tool parameter has no usable schema |

`VIT004` to `VIT008` are only reported when the project references [`Vitreous.Agents`](/Vitreous/guides/agent-tools/).

## VIT001

**No handler is registered for '`X`'.** Implement `I…Handler<X, …>` in any project that references Vitreous.

**Cause.** A command, query or stream query has no handler in the compilation or in any referenced project that references `Vitreous`. It is also reported for a handler that is a private nested type, which the generated code can't reference.

**Fix.** Add a handler, in the same project or in any project the entry-point project references. If the handler exists but is nested, make it `internal` or `public`. If the message is only dispatched by another application, suppress the warning. When the message is declared in the project that runs the generator, `#pragma warning disable VIT001` around its declaration suppresses it for that message alone. A message from a referenced project is reported without a source location, so suppress it with `<NoWarn>$(NoWarn);VIT001</NoWarn>` in the entry-point project, which turns it off for every message.

Sending a message that has no handler fails at runtime with `No handler registered for command 'X'`. See [Troubleshooting](/Vitreous/troubleshooting/).

## VIT002

**Multiple handlers found for '`X`'**: `HandlerA`, `HandlerB`. Dispatch is ambiguous — remove all but one handler.

**Cause.** A command, query or stream query has more than one handler. Each must have exactly one, so it is a build error.

**Fix.** Remove all but one handler. If several pieces of code need to react to the same thing, publish a [notification](/Vitreous/concepts/messages/#notifications) instead: notifications can have any number of handlers.

## VIT003

**Async iterator '`Stream`' on '`Handler`' returns `IAsyncEnumerable<T>` and has a `CancellationToken` parameter, but it is not decorated with `[EnumeratorCancellation]`.**

**Cause.** An async iterator in a stream query handler takes a `CancellationToken` without the `[EnumeratorCancellation]` attribute. A caller that cancels with `.WithCancellation(ct)` then can't stop the stream mid-way, because the token never reaches the iterator.

**Fix.** Add the attribute from `System.Runtime.CompilerServices`:

```csharp
using System.Runtime.CompilerServices;

protected override async IAsyncEnumerable<OrderDto> Stream(
    GetOrderTicksQuery query,
    [EnumeratorCancellation] CancellationToken ct)
```

See [Stream query handlers](/Vitreous/concepts/handlers/#stream-query-handlers).

## VIT004

**'`X`' cannot be an agent tool:** followed by the reason.

**Cause.** `[AgentTool]` is on a type that is abstract, generic, not accessible to the generated code, a notification or a stream query, or that implements none (or more than one) of `ICommand`, `ICommand<TResult>` and `IQuery<TResult>`.

**Fix.** Put `[AgentTool]` on a concrete, non-generic `public` or `internal` command or query. To let an agent read a stream, add a query that returns a list.

## VIT005

**Two or more agent tools are named '`name`'**: followed by the types. Give each a unique name with `[AgentTool("...")]`.

**Cause.** The model calls a tool by its name, so two tools can't share one. Names come from the attribute or from the type name (`GetOrderQuery` and `GetOrderCommand` both become `get_order`), also across referenced projects.

**Fix.** Name one of them: `[AgentTool("get_order_details")]`.

## VIT006

**'`name`' (`X`) is not a valid agent tool name**: use 1 to 64 letters, digits, underscores or hyphens.

**Cause.** OpenAI, Anthropic and Gemini reject other function names, so a run with that tool would fail.

**Fix.** Choose a name such as `k8s_restart_deployment`.

## VIT007

**Agent tool '`name`' (`X`) has no description.** Add an XML doc `<summary>`, a `[Description]` or `AgentTool.Description`.

**Cause.** The model reads the description to decide what the tool does and when to call it. Without one it can only guess from the name.

**Fix.** Add a `/// <summary>` to the message that says what the tool does and when to use it, and `<param>` tags for its arguments. The generator reads them even when the project has no XML documentation file.

## VIT008

**Parameter '`p`' of agent tool '`name`' has type '`T`', which tells the model nothing about the value to send.**

**Cause.** A parameter is typed `object`, which has an empty JSON schema, or is a dictionary with non-string keys, whose keys have no schema. The model has to guess what to send.

**Fix.** Use a concrete type: a record, an enum, a primitive, or a dictionary with `string` keys.

