---
title: Results and errors
description: The Result and Result<T> types every handler returns, and the Error type with its factory methods.
sidebar:
  order: 4
---

Handlers don't throw exceptions for failures you expect, such as an order that doesn't exist or a request that isn't valid. They return them as an `Error`, and the caller decides what to do. Exceptions stay for the unexpected: a database that is down, or a bug.

## Result type

Every handler returns `Result` (no value) or `Result<T>` (a value of type `T`). A result is either a success, with its value, or a failure, with an `Error`, never both. Both types are in the `Vitreous` namespace.

### Returning a result

Return the value or the error itself. Both convert to `Result<T>` implicitly:

```csharp
public async ValueTask<Result<OrderDto>> Handle(GetOrderQuery query, CancellationToken ct = default)
{
    var order = await db.Orders.FindAsync([query.OrderId], ct);
    if (order is null)
        return Error.NotFound($"Order {query.OrderId} not found."); // a failure

    return new OrderDto(order.Id, order.CustomerName, order.Product, order.Quantity, order.CreatedAt); // a success
}
```

A handler of a command without a value returns `Result.Success`, or an `Error`.

### Reading a result

```csharp
Result<Guid> result = await sender.Send(new CreateOrderCommand("Ada", "Widget", 2), ct);

if (result.IsSuccess)
    Console.WriteLine($"Created order {result.Value}");
else
    Console.WriteLine($"{result.Error.Code}: {result.Error.Message}"); // e.g. VALIDATION: CustomerName is required.
```

`IsSuccess` and `IsFailure` tell you which one it is. `Value` throws `InvalidOperationException` on a failure, and `Error` throws on a success, so check first.

### Working with results

These methods save the `if`:

```csharp
// Match: one function for success, one for failure; returns what they return
IResult response = result.Match(
    id    => Results.Created($"/orders/{id}", new { id }),
    error => Results.BadRequest(new { error.Code, error.Message }));

// Map: transform the value of a success; a failure passes through unchanged
Result<string> idText = result.Map(id => id.ToString());

// Bind: chain another step that can fail; it runs only after a success
Result<OrderDto> order = result.Bind(id => LoadOrder(id)); // LoadOrder returns Result<OrderDto>

// Async variant of Match
string summary = await result.MatchAsync(
    async id    => await DescribeOrderAsync(id),
    async error => error.Message);
```

`Unit` is a built-in struct that means "no value". You won't use it in handlers, but a pipeline behavior sees it as the result type of a command without a value. See [Void commands and Unit](/Vitreous/concepts/pipeline-behaviors/#void-commands-and-unit).

## Error type

`Error` is a record with a `Code`, a string such as `NOT_FOUND` that code can branch on, a `Message` for people, and optional `Extensions` with extra data. Create one with a factory method:

```csharp
Error.NotFound("Order 123 not found.")
Error.Validation("Invalid request.", failures: new Dictionary<string, string[]>
{
    ["customerId"] = ["Customer ID is required."],
    ["items"]      = ["At least one item is required."]
})
Error.Unauthorized("You do not have access to this resource.")
Error.Conflict("An order for this customer is already pending.")
Error.Internal("Unexpected failure.", exception: ex)
Error.Custom("PAYMENT_DECLINED", "Payment was declined by the processor.")
```

| Factory | `Code` |
|---|---|
| `Error.NotFound` | `NOT_FOUND` |
| `Error.Validation` | `VALIDATION`. The optional `failures` go in `Extensions["failures"]` |
| `Error.Unauthorized` | `UNAUTHORIZED` |
| `Error.Conflict` | `CONFLICT` |
| `Error.Internal` | `INTERNAL`. The exception is on `Error.Exception`, which isn't serialized; only its type name goes in `Extensions` |
| `Error.Custom` | the code you pass |

All factory methods accept an optional `code` override to replace the default code string.

`Error.Code` is a plain string, so one extension method can turn errors into HTTP responses. See [Mapping errors to HTTP status codes](/Vitreous/guides/http-error-mapping/).
