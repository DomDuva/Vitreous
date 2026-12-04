---
title: Handlers
description: Implementing command, query, notification and stream query handlers.
sidebar:
  order: 2
---

A handler is the class that does the work for one message. Implement the handler interface that matches the message's kind. Handlers are created by dependency injection, so take what they need, such as a `DbContext`, in the constructor. The examples use the `OrdersDbContext` from [Build your first feature](/Vitreous/getting-started/first-feature/).

```csharp
using Vitreous;
using Vitreous.Abstractions;

// ICommand<TResult>: returns a value
public sealed class CreateOrderCommandHandler(OrdersDbContext db) : ICommandHandler<CreateOrderCommand, Guid>
{
    public async ValueTask<Result<Guid>> Handle(CreateOrderCommand command, CancellationToken ct = default)
    {
        var order = new Order(Guid.NewGuid(), command.CustomerName, command.Product, command.Quantity, DateTimeOffset.UtcNow);
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return order.Id; // a Guid converts to Result<Guid> implicitly
    }
}

// ICommand: returns no value, only success or an Error
public sealed class DeleteOrderCommandHandler(OrdersDbContext db) : ICommandHandler<DeleteOrderCommand>
{
    public async ValueTask<Result> Handle(DeleteOrderCommand command, CancellationToken ct = default)
    {
        var deleted = await db.Orders.Where(o => o.Id == command.OrderId).ExecuteDeleteAsync(ct);
        return deleted == 0
            ? Error.NotFound($"Order {command.OrderId} not found.")
            : Result.Success;
    }
}

// IQuery<TResult>
public sealed class GetOrderQueryHandler(OrdersDbContext db) : IQueryHandler<GetOrderQuery, OrderDto>
{
    public async ValueTask<Result<OrderDto>> Handle(GetOrderQuery query, CancellationToken ct = default)
    {
        var order = await db.Orders.FindAsync([query.OrderId], ct);
        if (order is null)
            return Error.NotFound($"Order {query.OrderId} not found.");

        return new OrderDto(order.Id, order.CustomerName, order.Product, order.Quantity, order.CreatedAt);
    }
}

// INotification: any number of handlers, and they return nothing
public sealed class SendOrderConfirmationEmail(ILogger<SendOrderConfirmationEmail> logger)
    : INotificationHandler<OrderCreatedNotification>
{
    public ValueTask Handle(OrderCreatedNotification notification, CancellationToken ct = default)
    {
        logger.LogInformation("Sending the confirmation for order {OrderId}", notification.OrderId);
        return ValueTask.CompletedTask;
    }
}
```

The source generator emits a diagnostic if a command or query has no handler (`VIT001`, warning) or more than one handler (`VIT002`, error). See [Diagnostics](/Vitreous/reference/diagnostics/).

Handlers must be non-abstract, non-generic classes or records that are `public` or `internal`. Private nested handlers cannot be registered and are reported as `VIT001`.

## Stream query handlers

Stream queries have two handler patterns.

Both patterns need `using System.Runtime.CompilerServices;` for `[EnumeratorCancellation]`.

### StreamQueryHandler base class

**`StreamQueryHandler<TQuery, TResult>`** is recommended for most cases. Override the single `Stream` method and use `yield return` freely. The base class wraps it in a successful `Result` automatically.

```csharp
public sealed class GetOrderTicksHandler : StreamQueryHandler<GetOrderTicksQuery, OrderDto>
{
    protected override async IAsyncEnumerable<OrderDto> Stream(
        GetOrderTicksQuery query,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var count = Math.Clamp(query.Count, 1, 20);
        for (var i = 1; i <= count; i++)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Delay(TimeSpan.FromSeconds(1), ct);
            yield return new OrderDto(Guid.NewGuid(), $"Customer {i}", "Widget", i, DateTimeOffset.UtcNow);
        }
    }
}
```

Always decorate the `CancellationToken` parameter with `[EnumeratorCancellation]` so that callers using `.WithCancellation(ct)` can cancel mid-stream (the source generator emits `VIT003` if this is missing).

### IStreamQueryHandler interface

Implement **`IStreamQueryHandler<TQuery, TResult>`** when validation is required. C# does not allow `yield return` in a method that returns `ValueTask<…>`, so split the handler into two methods: `Handle` for setup/validation and a private iterator for item production. Return a failure `Result` from `Handle` to signal errors before any item is produced.

```csharp
public sealed class GetOrderTicksHandler : IStreamQueryHandler<GetOrderTicksQuery, OrderDto>
{
    public ValueTask<Result<IAsyncEnumerable<OrderDto>>> Handle(
        GetOrderTicksQuery query, CancellationToken ct = default)
    {
        if (query.Count <= 0)
            return new(Error.Validation("Count must be positive."));

        return new(Result<IAsyncEnumerable<OrderDto>>.Ok(Stream(query, ct)));
    }

    private async IAsyncEnumerable<OrderDto> Stream(
        GetOrderTicksQuery query,
        [EnumeratorCancellation] CancellationToken ct)
    {
        for (var i = 1; i <= query.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Delay(TimeSpan.FromSeconds(1), ct);
            yield return new OrderDto(Guid.NewGuid(), $"Customer {i}", "Widget", i, DateTimeOffset.UtcNow);
        }
    }
}
```

## Handler lifetimes

Handlers are registered as **scoped** by default (`DefaultHandlerLifetime` in [Options](/Vitreous/reference/options/)). In ASP.NET Core a scope is one request: every handler in a request shares that request's `DbContext`, and the next request gets new ones. `ISender` and `IPublisher` are scoped too.

- **Endpoints, controllers, pages and gRPC services** run inside a request scope, so inject `ISender` and use it.
- **A `BackgroundService` or other singleton** runs outside any request. Injecting `ISender` there fails with "Cannot resolve scoped service 'ISender' from root provider". Create a scope for each unit of work instead:

  ```csharp
  public sealed class NightlyReport(IServiceScopeFactory scopes) : BackgroundService
  {
      protected override async Task ExecuteAsync(CancellationToken ct)
      {
          await using var scope = scopes.CreateAsyncScope();
          var sender = scope.ServiceProvider.GetRequiredService<ISender>();
          await sender.Send(new BuildReportCommand(), ct);
      }
  }
  ```

- **`ServiceLifetime.Singleton`** makes the handlers, `ISender` and `IPublisher` singletons. Use it only when no handler depends on a scoped service such as a `DbContext`.

The [`vitreous-worker`](/Vitreous/guides/templates/#vitreous-worker) and [`vitreous-console`](/Vitreous/guides/templates/#vitreous-console) templates show both cases as working code.
