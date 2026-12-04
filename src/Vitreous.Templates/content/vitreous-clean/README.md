# VitreousClean.1

<!--#if (HostApi) -->
An ASP.NET Core minimal API built with [Vitreous](https://domduva.github.io/Vitreous/), in the layers of Clean Architecture.
<!--#elseif (HostMvc) -->
An ASP.NET Core MVC app built with [Vitreous](https://domduva.github.io/Vitreous/), in the layers of Clean Architecture.
<!--#elseif (HostRazor) -->
An ASP.NET Core Razor Pages app built with [Vitreous](https://domduva.github.io/Vitreous/), in the layers of Clean Architecture.
<!--#elseif (HostBlazor) -->
A Blazor Web App with interactive server rendering, built with [Vitreous](https://domduva.github.io/Vitreous/), in the layers of Clean Architecture.
<!--#elseif (HostGrpc) -->
An ASP.NET Core gRPC service built with [Vitreous](https://domduva.github.io/Vitreous/), in the layers of Clean Architecture.
<!--#elseif (HostConsole) -->
A command-line app built with [Vitreous](https://domduva.github.io/Vitreous/), in the layers of Clean Architecture.
<!--#else -->
A background service built with [Vitreous](https://domduva.github.io/Vitreous/), in the layers of Clean Architecture.
<!--#endif -->
The business rules are in the middle and know nothing about the database or the app around them.

## Layout

| Project | What is in it |
|---|---|
| `src/VitreousClean.1.Domain` | The business rules: the `Order` aggregate, the `Money` value object and the domain events |
<!--#if (UseValidation) -->
| `src/VitreousClean.1.Application` | The use cases, a file per message with its validator and handler: `PlaceOrder`, `ShipOrder`, `GetOrder`, `ListOrders`. `EmailCustomer` handles the domain events. `Abstractions/` is what the use cases need from outside |
<!--#else -->
| `src/VitreousClean.1.Application` | The use cases, a file per message with its handler: `PlaceOrder`, `ShipOrder`, `GetOrder`, `ListOrders`. `EmailCustomer` handles the domain events. `Abstractions/` is what the use cases need from outside |
<!--#endif -->
<!--#if (DbPostgres) -->
| `src/VitreousClean.1.Infrastructure` | Implements those abstractions: EF Core with PostgreSQL (Npgsql), and email |
<!--#elseif (DbSqlServer) -->
| `src/VitreousClean.1.Infrastructure` | Implements those abstractions: EF Core with SQL Server, and email |
<!--#elseif (DbMySql) -->
| `src/VitreousClean.1.Infrastructure` | Implements those abstractions: EF Core with MySQL, and email |
<!--#else -->
| `src/VitreousClean.1.Infrastructure` | Implements those abstractions: EF Core with SQLite, and email |
<!--#endif -->
<!--#if (HostApi) -->
| `src/VitreousClean.1.Api` | The host: endpoints, and the mapping from `Result` to HTTP |
<!--#elseif (HostMvc) -->
| `src/VitreousClean.1.Mvc` | The host: controllers and views. `Common/` puts validation errors on the form (`ModelState`) and shows the other errors on an error page |
<!--#elseif (HostRazor) -->
| `src/VitreousClean.1.Web` | The host: Razor Pages. `Common/` puts validation errors on the form (`ModelState`) and shows the other errors on an error page |
<!--#elseif (HostBlazor) -->
| `src/VitreousClean.1.Blazor` | The host: Razor components in `Components/`. `Common/` sends each message in a scope of its own (`ScopedSender`) and puts validation errors on the `EditForm` |
<!--#elseif (HostGrpc) -->
| `src/VitreousClean.1.Grpc` | The host: `Protos/orders.proto`, the service that implements it, and `Common/`, which turns an `Error` into a gRPC status with the validation failures as field violations |
<!--#elseif (HostConsole) -->
| `src/VitreousClean.1.Cli` | The host: verbs, and the mapping from `Result` to exit codes |
<!--#else -->
| `src/VitreousClean.1.Worker` | The host: a timer, and a scope per unit of work |
<!--#endif -->
<!--#if (UseAspire) -->
| `src/VitreousClean.1.AppHost` | Runs the app and the services it needs for development, and opens the Aspire dashboard |
| `src/VitreousClean.1.ServiceDefaults` | OpenTelemetry, health checks and resilience for the app |
<!--#endif -->
<!--#if (tests) -->
| `tests/` | A project for each layer, one for the host, and one for the dependency rule |
<!--#endif -->

## The dependency rule

Dependencies point inwards: HOSTPROJECT → Infrastructure → Application → Domain. The domain uses nothing but `Vitreous`, and only for its abstractions: business rules return a `Result`, and domain events are notifications. Application uses EF Core's `DbSet`, but no database provider.
<!--#if (tests) -->

`tests/VitreousClean.1.Architecture.Tests` checks this. It fails as soon as a layer uses something it shouldn't, and lists what each layer may use.
<!--#endif -->

## Run it

<!--#if (ServerDatabase && !UseAspire) -->
Start the database first. `compose.yaml` runs it in Docker, on the port its connection string expects:

```sh
docker compose up -d --wait
```

<!--#endif -->
<!--#if (HostApi) -->
```sh
<!--#if (UseAspire) -->
dotnet run --project src/VitreousClean.1.AppHost
<!--#else -->
dotnet run --project src/VitreousClean.1.Api
<!--#endif -->
```

<!--#if (UseDevUI) -->
Then open `/scalar/v1` for the API reference and `/vitreous` for the developer UI, which shows a live trace of every command, query and domain event.
<!--#else -->
Then open `/scalar/v1` for the API reference.
<!--#endif -->
<!--#elseif (HostMvc || HostRazor || HostBlazor) -->
```sh
<!--#if (UseAspire) -->
dotnet run --project src/VitreousClean.1.AppHost
<!--#else -->
dotnet run --project src/VitreousClean.1.HOSTPROJECT
<!--#endif -->
```

Place an order, then ship it. Shipping it a second time shows the conflict the domain returns.
<!--#if (UseDevUI) -->
`/vitreous` opens the developer UI, which shows a live trace of every command, query and domain event.
<!--#endif -->
<!--#if (HostBlazor) -->

The list is a static page. Placing and shipping are interactive: they run on the server over the circuit, a WebSocket that lasts as long as the tab. So does the circuit's DI scope, which is why the components send through `ScopedSender`, which gives every message a scope, and a `DbContext`, of its own. An `ISender` injected into a component would share one `DbContext` between every click of the tab.
<!--#endif -->
<!--#elseif (HostGrpc) -->
```sh
<!--#if (UseAspire) -->
dotnet run --project src/VitreousClean.1.AppHost
<!--#else -->
dotnet run --project src/VitreousClean.1.Grpc
<!--#endif -->
```

It speaks HTTP/2 without TLS (`"Protocols": "Http2"` in `appsettings.json`), and answers server reflection in Development, so [grpcurl](https://github.com/fullstorydev/grpcurl) and Postman can call it without the `.proto`:

```sh
grpcurl -plaintext -d '{"customerEmail":"ada@example.com","currency":"EUR","lines":[{"product":"Keyboard","quantity":2,"unitPrice":"49.90"}]}' localhost:5080 orders.OrderService/PlaceOrder
grpcurl -plaintext -d '{}' localhost:5080 orders.OrderService/ListOrders
grpcurl -plaintext -d '{"id":"<id>"}' localhost:5080 orders.OrderService/ShipOrder
```

Shipping an order a second time returns `FailedPrecondition`, the conflict the domain returns. Amounts travel as text, such as `"49.90"`: protobuf has no decimal type.
<!--#elseif (HostConsole) -->
```sh
dotnet run --project src/VitreousClean.1.Cli -- place ada@example.com Keyboard 2 49.90
dotnet run --project src/VitreousClean.1.Cli -- list
dotnet run --project src/VitreousClean.1.Cli -- ship <id>
```

Results go to stdout, errors and logs to stderr. The exit code is 0 on success, 1 when a handler returned an error, 2 for wrong arguments or invalid input, and 130 after Ctrl+C. Set `Logging__LogLevel__Default=Information` to log every command, query and email.
<!--#else -->
```sh
<!--#if (UseAspire) -->
dotnet run --project src/VitreousClean.1.AppHost
<!--#else -->
dotnet run --project src/VitreousClean.1.Worker
<!--#endif -->
```

In Development it places two sample orders, ships them, and keeps polling until you press Ctrl+C. `Shipping:Interval` in `appsettings.json` sets how often it looks for placed orders. An order that fails stays placed and is tried again on the next tick.
<!--#endif -->
<!--#if (caching == "redis" && HostConsole) -->

Queries are cached in Redis, which `docker compose up -d --wait` starts locally. The connection string is in `appsettings.json`. When Redis is down, queries still run, without the cache.
<!--#elseif (caching == "redis" && UseAspire) -->

Queries are cached in Redis, which the AppHost runs in a container. When Redis is down, queries still run, without the cache.
<!--#elseif (caching == "redis") -->

Queries are cached in Redis, which `docker compose up -d --wait` starts locally. The connection string is in `appsettings.Development.json`. When Redis is down, queries still run, without the cache.
<!--#endif -->
<!--#if (UseAspire) -->

<!--#if (ServerDatabase && caching == "redis") -->
`src/VitreousClean.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts the database and Redis in containers (Docker must be running), passes their connection strings to the app, then starts the app and opens the Aspire dashboard.
<!--#elseif (ServerDatabase) -->
`src/VitreousClean.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts the database in a container (Docker must be running), passes its connection string to the app, then starts the app and opens the Aspire dashboard.
<!--#elseif (caching == "redis") -->
`src/VitreousClean.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts Redis in a container (Docker must be running), passes its connection string to the app, then starts the app and opens the Aspire dashboard.
<!--#else -->
`src/VitreousClean.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts the app and opens the Aspire dashboard.
<!--#endif -->

The dashboard lists the app with its console logs. Its **Traces** page shows a span for every command, query and domain event, such as `vitreous command PlaceOrderCommand` with the `vitreous publish OrderPlaced` it led to and the `vitreous handle EmailCustomer` that handled it, and its **Metrics** page shows `vitreous.dispatch.duration`. Vitreous reports them through `System.Diagnostics`, and `AddServiceDefaults()` (`src/VitreousClean.1.ServiceDefaults`) subscribes to its `Vitreous` activity source and meter.

`dotnet run --project src/VitreousClean.1.HOSTPROJECT` still runs the app on its own, without the dashboard.
<!--#if (!Aspire17) -->

The AppHost uses Aspire 13.6, the last release that runs on .NET 8 and 9. From .NET 10 on, the templates use the current Aspire.
<!--#endif -->
<!--#endif -->

## The database

<!--#if (DbSqlite && HostConsole) -->
The orders are in a SQLite file in your local application data folder. Set the `ConnectionStrings__Database` environment variable to use another one.
<!--#elseif (DbSqlite) -->
The orders are in a SQLite file, `src/VitreousClean.1.HOSTPROJECT/VitreousClean.1.db`. Its connection string is in `appsettings.json`.
<!--#elseif (HostConsole) -->
The orders are in the database that `compose.yaml` runs. The connection string is in `appsettings.json`; set the `ConnectionStrings__Database` environment variable to use another database.
<!--#elseif (UseAspire) -->
The orders are in the database that the AppHost runs in a container. It passes the connection string to the app as `ConnectionStrings__Database`. The container is new each time the AppHost starts, so its data goes with it: add `.WithDataVolume()` in `AppHost.cs` to keep it. `appsettings.Development.json` has the connection string the app uses without the AppHost, and that `dotnet ef` reads.
<!--#else -->
The orders are in the database that `compose.yaml` runs. The connection string is in `appsettings.Development.json`. In other environments, set it in `ConnectionStrings__Database`.
<!--#endif -->
<!--#if (DbMySql && Framework == "net11.0") -->

MySql.EntityFrameworkCore has no EF Core 11 release yet, so the EF Core packages and `dotnet-ef` stay on 10.x, which runs on .NET 11. Move them all to 11.x together once it ships.
<!--#endif -->

<!--#if (HostConsole) -->
The app brings the database up to date each time it runs: it applies the [EF Core migrations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/) that haven't run yet. The project has none yet, so the first run creates the database from the model (`EnsureCreated`) and logs a reminder.
<!--#else -->
In Development, the app brings the database up to date when it starts: it applies the [EF Core migrations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/) that haven't run yet. The project has none yet, so the first run creates the database from the model (`EnsureCreated`) and logs a reminder.
<!--#endif -->
<!--#if (ServerDatabase && UseAspire) -->
A database created that way can't be migrated later, so add the first migration before the model changes. The AppHost's database is new on every run, so there is nothing to drop:
<!--#else -->
A database created that way can't be migrated later, so drop it and add the first migration before the model changes, or before you have data to keep:
<!--#endif -->

```sh
dotnet tool restore
<!--#if (!ServerDatabase || !UseAspire) -->
dotnet ef database drop -p src/VitreousClean.1.Infrastructure -s src/VitreousClean.1.HOSTPROJECT
<!--#endif -->
dotnet ef migrations add InitialCreate -p src/VitreousClean.1.Infrastructure -s src/VitreousClean.1.HOSTPROJECT
```

From then on, add a migration after each change to the model. `.config/dotnet-tools.json` pins `dotnet-ef` to the project's EF Core version.
<!--#if (!HostConsole) -->

In production, apply the migrations before the new version starts, not from the app, because several instances would each try to migrate: `dotnet ef migrations bundle` builds an executable that applies them, and `dotnet ef migrations script --idempotent` writes the SQL.
<!--#endif -->
<!--#if (ServerDatabase && !UseAspire) -->

On the first run, EF Core can log a connection error while it checks whether the database exists. It creates the database right after.
<!--#endif -->

There are no repositories. Handlers use EF Core through `IAppDbContext`: a `DbContext` already is a unit of work, and each `DbSet` a repository. `AppDbContext.SaveChangesAsync` saves, then publishes the domain events of the saved entities.
<!--#if (tests) -->

## Test it

```sh
dotnet test
```
<!--#if (ServerDatabase) -->

The infrastructure and host tests run on the real database, in a container that [Testcontainers](https://dotnet.testcontainers.org/) starts and removes, so Docker must be running. Each test class gets a database of its own. The application tests run the handlers on SQLite in memory.
<!--#endif -->
<!--#endif -->

## Add a use case

1. Put the business rule in the domain, as a method of the aggregate that returns a `Result`.
2. Create the message and its handler in `src/VitreousClean.1.Application`, with an item template or by hand:

   ```sh
   cd src/VitreousClean.1.Application/Orders
   dotnet new vitreous-command -n CancelOrder
   dotnet new vitreous-query -n GetOrderTotal --result decimal
   ```

   The handler throws until you write it, and the namespace follows the folder.
<!--#if (UseValidation) -->
   Add `--validation` for a validator.
<!--#endif -->
   For a domain event, run `dotnet new vitreous-notification -n OrderCancelled --handler false` in the domain project.

<!--#if (HostApi) -->
3. Map its endpoint in `src/VitreousClean.1.Api`, and call `ToHttpResult()` to turn the `Result` into a response.
<!--#elseif (HostMvc) -->
3. Send it from an action in `src/VitreousClean.1.Mvc/Controllers`. On failure, `ModelState.AddErrors()` puts a validation error back on the form, and `ToErrorView()` shows any other error.
<!--#elseif (HostRazor) -->
3. Send it from a page in `src/VitreousClean.1.Web/Pages`. On failure, `ModelState.AddErrors()` puts a validation error back on the form, and `ToErrorView()` shows any other error.
<!--#elseif (HostBlazor) -->
3. Send it through `ScopedSender` from a component in `src/VitreousClean.1.Blazor/Components/Pages`. On failure, `AddErrors()` puts a validation error on the `EditForm`, and `<ErrorView>` shows any other error.
<!--#elseif (HostGrpc) -->
3. Add its call to `Protos/orders.proto` in `src/VitreousClean.1.Grpc`, and override it in `Services/OrderGrpcService.cs`. On failure, `throw error.ToRpcException()` turns the `Error` into a gRPC status, with the validation failures as field violations.
<!--#elseif (HostConsole) -->
3. Add its verb to `OrderCli` in `src/VitreousClean.1.Cli`, and call `ToExitCode()` to turn the `Result` into an exit code.
<!--#else -->
3. Send it from a worker in `src/VitreousClean.1.Worker`, in a scope of its own.
<!--#endif -->

The source generator is installed on the host only. It finds the handlers in every layer at build time, so there is nothing to register.

## Coding agents

The Vitreous package ships two agent skills that keep a coding agent to this layout: which layer each piece goes in, EF Core without repositories, aggregates that return `Result`, and domain events published after saving. Copy them into the folder your agent reads:

```sh
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install                               # .agents/skills, for most agents
dotnet-package-skills install --destination .claude/skills  # Claude Code
```

Run it again after you upgrade Vitreous, so the skills match the version you use. See [Coding agents](https://domduva.github.io/Vitreous/guides/coding-agents/).

## Learn more

- [Project templates](https://domduva.github.io/Vitreous/guides/templates/): every option of this template
- [Clean Architecture and DDD](https://domduva.github.io/Vitreous/guides/clean-architecture-ddd/)
- [Commands, queries and notifications](https://domduva.github.io/Vitreous/concepts/messages/)
- [Results and errors](https://domduva.github.io/Vitreous/concepts/results-and-errors/)
- [Pipeline behaviors](https://domduva.github.io/Vitreous/concepts/pipeline-behaviors/)
<!--#if (UseValidation) -->
- [Validation](https://domduva.github.io/Vitreous/guides/validation/)
<!--#endif -->
<!--#if (UseCaching) -->
- [Caching](https://domduva.github.io/Vitreous/guides/caching/)
<!--#endif -->
<!--#if (UseDevUI) -->
- [Developer UI](https://domduva.github.io/Vitreous/guides/developer-ui/)
<!--#endif -->
