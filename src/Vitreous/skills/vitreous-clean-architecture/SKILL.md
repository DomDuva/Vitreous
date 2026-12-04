---
name: vitreous-clean-architecture
description: How to structure a layered .NET solution (Clean Architecture, onion, hexagonal; Domain, Application, Infrastructure and a host) that uses Vitreous, the source-generated mediator. Use it when creating such a solution, adding a project or a feature to one, deciding which layer a message, handler, validator, behavior, DbContext or domain event handler goes in, or wiring the projects and DI together; also when someone asks for repositories or a unit of work on top of EF Core in a Vitreous app. Pair it with vitreous-ddd for the domain model.
---

# Clean Architecture with Vitreous

The layers keep the business rules independent of the database and of the app around them. Vitreous fits because messages, handlers and domain events are plain types implementing interfaces from the core package, and the source generator in the host finds handlers in every referenced project at build time, so no layer registers itself or scans assemblies.

**Start from the template when you can.** It creates all of this, with tests, and builds on the first try:

```sh
dotnet new install Vitreous.Templates
dotnet new vitreous-clean -n Shop                                  # host: api (default)
dotnet new vitreous-clean -n Shop --host mvc --database postgres   # host: api|mvc|razor|blazor|grpc|console|worker
                                                                   # database: sqlite (default)|postgres|sqlserver|mysql; add --aspire for an AppHost
```

## The projects and the dependency rule

Dependencies point inward. Nothing in an inner layer references an outer one.

```
Shop.Api (host)        → Infrastructure, Application, Domain; Vitreous.SourceGeneration (only here)
Shop.Infrastructure    → Application, Domain; EF Core provider, external services
Shop.Application       → Domain; Vitreous, FluentValidation, Microsoft.EntityFrameworkCore (no provider)
Shop.Domain            → Vitreous only (for Result, Error, INotification); no EF Core, no DI, no handlers
```

| Put this | In |
|---|---|
| Aggregates, entities, value objects, domain events (`INotification` records), `IHasDomainEvents` | Domain |
| Commands, queries and their handlers and validators (one file per use case), DTOs, `IAppDbContext` and other ports (`IEmailSender`, `IClock`), application policy behaviors, handlers of domain events that only touch the database | Application |
| `AppDbContext : DbContext, IAppDbContext`, EF mappings, migrations, adapters such as an SMTP `IEmailSender`, notification handlers that call external systems | Infrastructure |
| `Program.cs`, endpoints/controllers/pages, HTTP error mapping, cross-cutting behaviors such as logging, DI composition | Host |

## Data access: EF Core directly, no repositories

A `DbContext` is already a unit of work and each `DbSet` a repository. Don't add `IRepository<T>`, `IOrderRepository` or a `UnitOfWork` class on top: they hide EF Core's querying and add a layer to change for every query. Application declares the data its handlers need, Infrastructure implements it:

```csharp
// Application/Abstractions/IAppDbContext.cs
public interface IAppDbContext
{
    DbSet<Order> Orders { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);   // saves, then publishes the domain events
}
```

Handlers query with LINQ and project straight to DTOs (`AsNoTracking().Where(...).Select(o => new OrderDto(...))`), and load the aggregate to change it. Application references `Microsoft.EntityFrameworkCore` for `DbSet` and the async operators, never a provider package.

## Wiring

```csharp
// Infrastructure/DependencyInjection.cs
public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
{
    services.AddDbContext<AppDbContext>(o => o.UseNpgsql(configuration.GetConnectionString("Database")));
    services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
    return services;
}

// Application/DependencyInjection.cs
public static IServiceCollection AddApplication(this IServiceCollection services)
{
    services.AddVitreousValidation();                                   // Vitreous.FluentValidation
    services.AddValidatorsFromAssemblyContaining<PlaceOrderCommand>();
    return services;
}

// Host/Program.cs
builder.Services.AddVitreousHandlers();          // generated in the host; finds the handlers of every layer
builder.Services.AddVitreousBehavior(typeof(LoggingBehavior<,>));
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
```

- `Vitreous.SourceGeneration` goes in the host only. Every other project references just `Vitreous`. A test project may install the generator too; its generated types are `internal`, so they don't clash.
- `AddVitreousHandlers()` must be called before `AddVitreousBehavior`. Behaviors in any layer are found by the generator; register each once in the host or in `AddApplication()`.
- Domain events are published by `AppDbContext.SaveChangesAsync` after a successful save. See the vitreous-ddd skill for the aggregate side and the full `SaveChangesAsync`.

## The Vitreous API in each layer

- Messages and handler interfaces are in `Vitreous.Abstractions`; `Result`, `Error` and the registration methods are in `Vitreous`.
- `record PlaceOrderCommand(...) : ICommand<OrderId>` with `ICommandHandler<PlaceOrderCommand, OrderId>`; `ICommand` (no value) with `ICommandHandler<T>`; `IQuery<T>` with `IQueryHandler<TQuery, T>`; `INotification` with any number of `INotificationHandler<T>`. `Handle(message, CancellationToken ct = default)` returns `ValueTask<Result<T>>`, `ValueTask<Result>` or, for notifications, `ValueTask`.
- Return the value or an `Error` (`Error.NotFound`, `Error.Validation(message, failures)`, `Error.Conflict`, ...); both convert to `Result<T>` implicitly. Throw only for bugs and outages.
- Endpoints inject `ISender` (commands, queries) or `IPublisher` (notifications) and turn the `Result` into a response in one helper: copy `ToHttpResult` from [references/http-and-testing.md](references/http-and-testing.md).
- `ISender` and `IPublisher` are scoped. A worker or other singleton creates a scope per unit of work and resolves `ISender` from it.

## Enforce the rule with a test

```csharp
[Fact]
public void Domain_uses_only_Vitreous() =>
    Assert.Empty(typeof(Order).Assembly.GetReferencedAssemblies()
        .Select(a => a.Name!)
        .Where(n => n.StartsWith("Shop.") || n.StartsWith("Microsoft.EntityFrameworkCore")));
```

The template's `Shop.Architecture.Tests` lists the allowed references of each layer this way, with no extra package.

## Checklist for a new feature

1. Domain: the behavior on the aggregate, returning `Result`; a domain event if something else should react.
2. Application: `Orders/DoThing.cs` with the command or query, its validator and its handler using `IAppDbContext`.
3. Infrastructure: only if the model or an external call changed (mapping, migration, adapter).
4. Host: the endpoint, which sends the message and maps the `Result`.
5. Tests: the rule in Domain tests, the handler in Application tests (SQLite in memory), the endpoint in host tests.

More: [references/layout.md](references/layout.md) for the full solution layout, the csproj references and migrations; [references/http-and-testing.md](references/http-and-testing.md) for the error mapping and the handler and endpoint tests. Docs: https://domduva.github.io/Vitreous/guides/clean-architecture-ddd/ and https://domduva.github.io/Vitreous/guides/templates/#vitreous-clean
