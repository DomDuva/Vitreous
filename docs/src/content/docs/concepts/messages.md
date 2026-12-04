---
title: Messages
description: Commands, queries, stream queries and notifications.
sidebar:
  order: 1
---

A message is a small object, usually a `record`, that describes one operation and carries the data it needs. Vitreous has three kinds, plus stream queries for results that arrive one item at a time. Each kind is marked by the interface it implements, from the `Vitreous.Abstractions` namespace.

The examples continue the orders API from [Build your first feature](/Vitreous/getting-started/first-feature/), where `OrderDto` is defined.

## Commands

Commands change state: create, update or delete something. A command has exactly one handler, and its handler returns a `Result`.

```csharp
// Command with a return value: the new order's ID
public sealed record CreateOrderCommand(string CustomerName, string Product, int Quantity) : ICommand<Guid>;

// Command with no meaningful return value
public sealed record DeleteOrderCommand(Guid OrderId) : ICommand;
```

## Queries

Queries only read, so sending the same query twice gives the same answer if nothing changed in between. A query has exactly one handler.

```csharp
public sealed record GetOrderQuery(Guid OrderId) : IQuery<OrderDto>;
public sealed record ListOrdersQuery : IQuery<IReadOnlyList<OrderDto>>;
```

Only queries can be cached: implement `ICacheableQuery<T>` instead of `IQuery<T>`. See [Caching](/Vitreous/guides/caching/).

## Notifications

Notifications say that something happened. Any number of handlers can react to one, including none: sending a confirmation email and updating a report can be two handlers of the same notification.

```csharp
public sealed record OrderCreatedNotification(Guid OrderId) : INotification;
```

`await publisher.Publish(notification)` returns after every handler has run. It doesn't move the work to the background. By default the handlers run one after another, and the first exception stops the rest and reaches the caller. Set `NotificationPublishStrategy = NotificationPublishStrategy.Parallel` in `VitreousOptions` to run them concurrently with `Task.WhenAll` instead: every handler runs to completion, and their exceptions are collected into an `AggregateException`.

`Publish` dispatches on the notification's runtime type, like `Send`. See [Which handlers a notification reaches](/Vitreous/concepts/dispatching/#which-handlers-a-notification-reaches).

## Stream queries

Stream queries are queries whose handler returns its items one at a time, as an `IAsyncEnumerable<T>`, instead of a complete list. Use them when the data is too large to load at once, or when the caller should process items as they arrive. A stream query has exactly one handler.

```csharp
public sealed record GetOrderTicksQuery(int Count = 5) : IStreamQuery<OrderDto>;
```

Messages may be classes, records, or record structs, and may be nested inside other public or internal types. Next: [Handlers](/Vitreous/concepts/handlers/).
