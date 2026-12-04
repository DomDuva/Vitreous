# Solution layout, references and migrations

This is what `dotnet new vitreous-clean -n Shop` creates. Use it as the target shape when building the solution by hand.

```text
Shop/
  Shop.slnx
  Directory.Build.props        target framework, nullable, warnings as errors
  Directory.Packages.props     central package versions
  src/
    Shop.Domain/
      Money.cs                 value object
      IHasDomainEvents.cs
      Orders/                  Order (aggregate), OrderLine, OrderId, OrderStatus, OrderPlaced, OrderShipped
    Shop.Application/
      DependencyInjection.cs   AddApplication(): validation behavior, validators
      Abstractions/            IAppDbContext, IEmailSender
      Common/LoggingBehavior.cs
      Orders/
        PlaceOrder.cs          command + validator + handler
        ShipOrder.cs           command without a result
        GetOrder.cs            query
        ListOrders.cs          stream query
        EmailCustomer.cs       handles OrderPlaced and OrderShipped
    Shop.Infrastructure/
      DependencyInjection.cs   AddInfrastructure(): EF Core, email; MigrateDatabaseAsync()
      Persistence/AppDbContext.cs, OrderConfiguration.cs
      Email/
    Shop.Api/                  Program.cs, endpoints, ResultHttpExtensions
  tests/
    Shop.Domain.Tests/         business rules as plain classes
    Shop.Application.Tests/    handlers on SQLite in memory
    Shop.Infrastructure.Tests/ mapping and domain events on the real provider
    Shop.Architecture.Tests/   the dependency rule
    Shop.Api.Tests/            WebApplicationFactory over HTTP
```

## Project references

```sh
dotnet new classlib -n Shop.Domain          -o src/Shop.Domain
dotnet new classlib -n Shop.Application     -o src/Shop.Application
dotnet new classlib -n Shop.Infrastructure  -o src/Shop.Infrastructure
dotnet new web      -n Shop.Api             -o src/Shop.Api

dotnet add src/Shop.Domain         package Vitreous
dotnet add src/Shop.Application    reference src/Shop.Domain
dotnet add src/Shop.Application    package Vitreous.FluentValidation
dotnet add src/Shop.Application    package FluentValidation.DependencyInjectionExtensions
dotnet add src/Shop.Application    package Microsoft.EntityFrameworkCore --version '10.*'          # match your .NET major
dotnet add src/Shop.Infrastructure reference src/Shop.Application
dotnet add src/Shop.Infrastructure package Microsoft.EntityFrameworkCore.Sqlite --version '10.*'   # or Npgsql/SqlServer
dotnet add src/Shop.Api            reference src/Shop.Infrastructure
dotnet add src/Shop.Api            package Vitreous.SourceGeneration
```

Microsoft packages ship one major version per .NET release and the newest supports only the newest .NET, so pin the major that matches the target framework. Vitreous packages support .NET 8 to 11 in one version.

## Migrations

```sh
dotnet tool install dotnet-ef --version '10.*'      # or restore it from .config/dotnet-tools.json
dotnet ef migrations add InitialCreate -p src/Shop.Infrastructure -s src/Shop.Api
dotnet ef database update            -p src/Shop.Infrastructure -s src/Shop.Api
```

Migrations live in Infrastructure; the host is the startup project. In Development the template applies pending migrations at startup, or calls `EnsureCreated` while there are none; a database created by `EnsureCreated` can't be migrated later, so drop it before adding the first migration. In production, apply migrations before the new version starts (`dotnet ef migrations bundle` or `migrations script --idempotent`).

## Hosts other than an API

- **Worker / BackgroundService:** a singleton, so create a scope per unit of work and resolve `ISender` from it.
- **Console:** build a Generic Host, create a scope, send, and turn the `Result` into an exit code.
- **Blazor Server:** a circuit's DI scope lives as long as the browser tab, so send each message in a scope of its own (the template's `ScopedSender`), or every message shares one `DbContext`.
- **MVC / Razor Pages / gRPC:** map `Error.Code` to `ModelState` errors and an error view, or to an `RpcException` status, in one helper, as the HTTP mapping does.
