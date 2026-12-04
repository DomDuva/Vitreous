---
name: vitreous-ddd
description: Domain-driven design with Vitreous, the source-generated mediator for .NET - aggregates whose factory methods and behaviors return Result instead of throwing, value objects, strongly typed IDs, and domain events as Vitreous notifications published by the DbContext after SaveChanges. Use it when modelling or changing a domain model, an aggregate, an entity's business rules or invariants, a value object, or a domain event in a project that uses Vitreous, or when mapping such a model with EF Core. Pair it with vitreous-clean-architecture for where each piece lives.
---

# Domain-driven design with Vitreous

The domain model enforces the business rules, so an object that breaks one can't exist, whoever calls it: an endpoint, a background job or a test. With Vitreous the domain references the core `Vitreous` package for three things only: `Result`, `Error` and `INotification`. It has no handlers, no DI, no EF Core.

A broken rule is an **expected failure**, so it is returned as an `Error`, not thrown. Throw only for bugs in the caller (a programming error that should never happen), such as adding two currencies.

## Aggregates

- Private constructor; a static factory (`Create`, `Place`, `Register`) that checks the rules and returns `Result<TAggregate>`.
- Properties with `get` or `private set`; collections exposed as `IReadOnlyList<T>` over a private list.
- State changes only through methods that check the rules and return `Result` (or `Result<T>`).
- `Error.Validation(message, failures)` for invalid input, with failures keyed by property name, the same shape as FluentValidation's, so both become the same `400`. `Error.Conflict` for a state that forbids the operation (shipping an order twice). `Error.NotFound` belongs in the handler that looked the aggregate up, not in the aggregate.

```csharp
using Vitreous;
using Vitreous.Abstractions;

public sealed class Order : IHasDomainEvents
{
    public const int MaxLines = 50;

    private readonly List<OrderLine>     _lines        = [];
    private readonly List<INotification> _domainEvents = [];

    private Order(OrderId id, string customerEmail, DateTimeOffset placedAt)   // EF Core binds this by parameter name
    {
        Id = id; CustomerEmail = customerEmail; PlacedAt = placedAt;
    }

    public OrderId        Id            { get; }
    public string         CustomerEmail { get; }
    public DateTimeOffset PlacedAt      { get; }
    public OrderStatus    Status        { get; private set; }
    public IReadOnlyList<OrderLine> Lines => _lines;

    public static Result<Order> Place(string customerEmail, IReadOnlyCollection<OrderLine> lines, DateTimeOffset placedAt)
    {
        var failures = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(customerEmail))
            failures[nameof(CustomerEmail)] = ["An order needs a customer email."];
        if (lines.Count is 0 or > MaxLines)
            failures[nameof(Lines)] = [$"An order needs between 1 and {MaxLines} lines."];
        if (failures.Count > 0)
            return Error.Validation("The order is invalid.", failures);

        var order = new Order(OrderId.New(), customerEmail, placedAt);
        order._lines.AddRange(lines);
        order._domainEvents.Add(new OrderPlaced(order.Id, customerEmail));
        return order;
    }

    public Result Ship(DateTimeOffset shippedAt)
    {
        if (Status != OrderStatus.Placed)
            return Error.Conflict($"Order {Id} was shipped already.");

        Status = OrderStatus.Shipped;
        _domainEvents.Add(new OrderShipped(Id, CustomerEmail));
        return Result.Success;
    }

    public IReadOnlyList<INotification> DequeueDomainEvents()
    {
        var events = _domainEvents.ToArray();
        _domainEvents.Clear();
        return events;
    }
}
```

The handler stays thin: it calls the domain, returns the `Error` unchanged on failure, and saves on success.

```csharp
var placed = Order.Place(command.CustomerEmail, lines, clock.UtcNow);
if (placed.IsFailure)
    return placed.Error;

db.Orders.Add(placed.Value);
await db.SaveChangesAsync(ct);   // saves, then publishes OrderPlaced
return placed.Value.Id;
```

When building an aggregate from several value objects, collect all their failures before returning, so the caller sees every problem at once, not only the first.

## Value objects and IDs

A value object is a `sealed record` with a private constructor and a `Create` that returns `Result<T>`, so a value that exists is valid. Records give value equality for free.

```csharp
public sealed record Money
{
    private Money(decimal amount, string currency) { Amount = amount; Currency = currency; }
    public decimal Amount   { get; }
    public string  Currency { get; }

    public static Result<Money> Create(decimal amount, string currency) =>
        amount < 0
            ? Error.Validation("The amount is invalid.", new Dictionary<string, string[]> { [nameof(Amount)] = ["An amount can't be negative."] })
            : new Money(amount, currency);
}

public readonly record struct OrderId(Guid Value)
{
    public static OrderId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}
```

Strongly typed IDs stop an `OrderId` being passed where a `CustomerId` is expected. Map them with an EF Core value conversion (`HasConversion(id => id.Value, value => new OrderId(value))`).

## Domain events

A domain event is a past-tense record implementing `INotification` from `Vitreous.Abstractions`: `public sealed record OrderPlaced(OrderId OrderId, string CustomerEmail) : INotification;`. Any number of `INotificationHandler<OrderPlaced>` in Application or Infrastructure can react, and the domain doesn't know about them.

The aggregate only **records** events; it never publishes them, because it has no `IPublisher` and isn't saved yet. The domain declares:

```csharp
public interface IHasDomainEvents
{
    IReadOnlyList<INotification> DequeueDomainEvents();   // returns the events and clears them
}
```

Infrastructure's `AppDbContext` publishes them **after** a successful save, so no handler sees data that wasn't stored:

```csharp
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, IPublisher publisher)
    : DbContext(options), IAppDbContext
{
    public DbSet<Order> Orders => Set<Order>();

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        var domainEvents = ChangeTracker.Entries<IHasDomainEvents>()
            .SelectMany(e => e.Entity.DequeueDomainEvents())
            .ToList();

        var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);

        foreach (var domainEvent in domainEvents)
            await publisher.Publish(domainEvent, ct);   // dispatches on the runtime type: OrderPlaced reaches OrderPlaced handlers
        return saved;
    }
}
```

`IPublisher` is scoped like the `DbContext`, so inject it in the constructor. `Publish` runs the handlers one after another and returns when they are done; set `NotificationPublishStrategy.Parallel` in `AddVitreousHandlers(options => ...)` to run them concurrently. Handlers that send email or call other systems run after the commit, so a failure there doesn't roll the data back; use an outbox if that matters.

## EF Core mapping without polluting the domain

Put the mapping in an `IEntityTypeConfiguration<Order>` in Infrastructure, so the domain carries no EF attributes:

```csharp
order.HasKey(o => o.Id);
order.Property(o => o.Id).HasConversion(id => id.Value, value => new OrderId(value)).ValueGeneratedNever();
order.Property(o => o.Status).HasConversion<string>().IsConcurrencyToken();   // two ships at once: one wins
order.Ignore(o => o.Total);                                                   // computed, not stored
order.HasMany(o => o.Lines).WithOne().HasForeignKey("OrderId");               // EF finds the _lines field by convention
order.Navigation(o => o.Lines).AutoInclude();                                 // an Order is always loaded whole
line.ComplexProperty(l => l.UnitPrice);                                       // a value object inside its owner's table
```

EF Core calls the private constructor, binding parameters to properties by name, and sets `private set` properties directly.

## Tests

Domain rules are tested as plain classes, with no database: call `Order.Place(...)`, assert `IsFailure` and `Error.Code == "VALIDATION"` and the failure keys, or assert the recorded events with `DequeueDomainEvents()`.

Docs: https://domduva.github.io/Vitreous/guides/clean-architecture-ddd/ . A complete, tested example: `dotnet new vitreous-clean -n Shop`.
