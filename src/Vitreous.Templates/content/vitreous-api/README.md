# VitreousApi.1

An ASP.NET Core minimal API built with [Vitreous](https://domduva.github.io/Vitreous/). Its code is organized in **vertical slices**: each feature keeps its message, handler and endpoint in one file, so you read, change or delete a feature in one place.

## Layout

```text
src/VitreousApi.1/
  Program.cs                  service registration and the pipeline behaviors
  Common/                     code every feature shares: Result → HTTP mapping, logging behavior
<!--#if (UseEfCore) -->
  Data/                       the EF Core DbContext, and the migration at startup
<!--#endif -->
  Features/Todos/             one feature: a file per command or query, plus its endpoints
<!--#if (UseValidation) -->
    CreateTodo.cs             command + validator + handler + endpoint
<!--#else -->
    CreateTodo.cs             command + handler + endpoint
<!--#endif -->
<!--#if (UseCaching) -->
    GetTodo.cs                cached query
<!--#else -->
    GetTodo.cs                query
<!--#endif -->
    ListTodos.cs              stream query (IAsyncEnumerable)
    CompleteTodo.cs           command without a result, publishes TodoCompleted
    TodoCompleted.cs          notification and its handler
<!--#if (UseEfCore) -->
    Todo.cs                   the entity and its table mapping
<!--#else -->
    TodoStore.cs              in-memory storage (EF Core isn't AOT-compatible)
<!--#endif -->
    TodoDto.cs                what the endpoints return
<!--#if (aot) -->
  Common/AppJsonContext.cs    every JSON type, for the source-generated serializer
<!--#endif -->
<!--#if (UseAspire) -->
src/VitreousApi.1.AppHost/         runs the app for development and opens the Aspire dashboard
src/VitreousApi.1.ServiceDefaults/ OpenTelemetry, health checks and resilience for the app
<!--#endif -->
<!--#if (tests) -->
tests/                        endpoint tests (WebApplicationFactory) and handler tests
<!--#endif -->
```

## Run it

<!--#if (ServerDatabase && !UseAspire) -->
Start the database first. `compose.yaml` runs it in Docker, on the port its connection string expects:

```sh
docker compose up -d --wait
```

<!--#endif -->
```sh
<!--#if (UseAspire) -->
dotnet run --project src/VitreousApi.1.AppHost
<!--#else -->
dotnet run --project src/VitreousApi.1
<!--#endif -->
```

<!--#if (UseOpenApi && UseDevUI) -->
Then open `/scalar/v1` for the API reference and `/vitreous` for the developer UI, which shows a live trace of every command and query.
<!--#elseif (UseOpenApi) -->
Then open `/scalar/v1` for the API reference.
<!--#endif -->
<!--#if (caching == "redis") -->

<!--#if (UseAspire) -->
Queries are cached in Redis, which the AppHost runs in a container. When Redis is down, queries still run, without the cache.
<!--#else -->
Queries are cached in Redis, which `docker compose up -d --wait` starts locally. The connection string is in `appsettings.Development.json`. When Redis is down, queries still run, without the cache.
<!--#endif -->
<!--#endif -->
<!--#if (UseAspire) -->

<!--#if (ServerDatabase && caching == "redis") -->
`src/VitreousApi.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts the database and Redis in containers (Docker must be running), passes their connection strings to the app, then starts the app and opens the Aspire dashboard.
<!--#elseif (ServerDatabase) -->
`src/VitreousApi.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts the database in a container (Docker must be running), passes its connection string to the app, then starts the app and opens the Aspire dashboard.
<!--#elseif (caching == "redis") -->
`src/VitreousApi.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts Redis in a container (Docker must be running), passes its connection string to the app, then starts the app and opens the Aspire dashboard.
<!--#else -->
`src/VitreousApi.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts the app and opens the Aspire dashboard.
<!--#endif -->

The dashboard lists the app with its address and console logs. Its **Traces** page shows a span for every command, query and notification under the request that sent it, such as `vitreous command CreateTodoCommand`, and its **Metrics** page shows `vitreous.dispatch.duration`. Vitreous reports them through `System.Diagnostics`, and `AddServiceDefaults()` (`src/VitreousApi.1.ServiceDefaults`) subscribes to its `Vitreous` activity source and meter.

`dotnet run --project src/VitreousApi.1` still runs the app on its own, without the dashboard.
<!--#if (!Aspire17) -->

The AppHost uses Aspire 13.6, the last release that runs on .NET 8 and 9. From .NET 10 on, the templates use the current Aspire.
<!--#endif -->
<!--#endif -->
<!--#if (UseEfCore) -->

## The database

<!--#if (DbSqlite) -->
The todos are in a SQLite file, `src/VitreousApi.1/VitreousApi.1.db`. Its connection string is in `appsettings.json`.
<!--#elseif (UseAspire) -->
The todos are in the database that the AppHost runs in a container. It passes the connection string to the app as `ConnectionStrings__Database`. The container is new each time the AppHost starts, so its data goes with it: add `.WithDataVolume()` in `AppHost.cs` to keep it. `appsettings.Development.json` has the connection string the app uses without the AppHost, and that `dotnet ef` reads.
<!--#else -->
The todos are in the database that `compose.yaml` runs. The connection string is in `appsettings.Development.json`. In other environments, set it in `ConnectionStrings__Database`.
<!--#endif -->
<!--#if (DbMySql && Framework == "net11.0") -->

MySql.EntityFrameworkCore has no EF Core 11 release yet, so the EF Core packages and `dotnet-ef` stay on 10.x, which runs on .NET 11. Move them all to 11.x together once it ships.
<!--#endif -->

Handlers use `AppDbContext` directly: a `DbContext` already is a unit of work, and each `DbSet` a repository. Each feature maps its own entities, as `Todo.cs` does.

In Development, the app brings the database up to date when it starts: it applies the [EF Core migrations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/) that haven't run yet. The project has none yet, so the first run creates the database from the model (`EnsureCreated`) and logs a reminder.
<!--#if (ServerDatabase && UseAspire) -->
A database created that way can't be migrated later, so add the first migration before the model changes. The AppHost's database is new on every run, so there is nothing to drop:
<!--#else -->
A database created that way can't be migrated later, so drop it and add the first migration before the model changes, or before you have data to keep:
<!--#endif -->

```sh
dotnet tool restore
<!--#if (!ServerDatabase || !UseAspire) -->
dotnet ef database drop -p src/VitreousApi.1
<!--#endif -->
dotnet ef migrations add InitialCreate -p src/VitreousApi.1
```

From then on, add a migration after each change to the model. `.config/dotnet-tools.json` pins `dotnet-ef` to the project's EF Core version.

In production, apply the migrations before the new version starts, not from the app, because several instances would each try to migrate: `dotnet ef migrations bundle` builds an executable that applies them, and `dotnet ef migrations script --idempotent` writes the SQL.
<!--#if (ServerDatabase && !UseAspire) -->

On the first run, EF Core can log a connection error while it checks whether the database exists. It creates the database right after.
<!--#endif -->
<!--#endif -->
<!--#if (tests) -->

## Test it

```sh
dotnet test
```
<!--#if (ServerDatabase) -->

The endpoint tests run on the real database, in a container that [Testcontainers](https://dotnet.testcontainers.org/) starts and removes, so Docker must be running. The handler tests run on SQLite in memory.
<!--#endif -->
<!--#endif -->
<!--#if (aot) -->

## Publish with Native AOT

```sh
dotnet publish src/VitreousApi.1 -c Release -r linux-x64
```

The output is one native executable under `src/VitreousApi.1/bin/Release/net10.0/linux-x64/publish/`. Trim and AOT warnings fail the build. Every type an endpoint reads or writes must be listed in `Common/AppJsonContext.cs`.
<!--#endif -->

## Add a feature

1. Add a folder under `Features/`, or a file to an existing one.
2. Create the message and its handler in that folder, with an item template or by hand:

   ```sh
   cd src/VitreousApi.1/Features/Orders
   dotnet new vitreous-command -n PlaceOrder --result Guid
   dotnet new vitreous-query -n GetOrder
   ```

   The handler throws until you write it, and the namespace follows the folder.
<!--#if (UseValidation) -->
   Add `--validation` for a validator.
<!--#endif -->

3. Map its endpoint, and call `ToHttpResult()` to turn the `Result` into a response.

The source generator registers new handlers at build time, so there is nothing to add to `Program.cs`.

## Learn more

- [Project templates](https://domduva.github.io/Vitreous/guides/templates/): every option of this template
- [Your first feature](https://domduva.github.io/Vitreous/getting-started/first-feature/)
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
<!--#if (aot) -->
- [Native AOT](https://domduva.github.io/Vitreous/guides/native-aot/)
<!--#endif -->
