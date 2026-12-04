# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

---

## [1.0.0] - 2026-12-04

The first stable release. From here on, the public API of every package follows [Semantic Versioning](https://semver.org): a 1.x release doesn't break code built against an earlier 1.x. `Vitreous.Agents` and `Vitreous.Agents.Mcp` stay `[Experimental("VITAGENTS001")]`, outside that promise, and so do the `Vitreous.Internal` types and `[EditorBrowsable(Never)]` members the generated code uses. Apps see no API changes apart from the developer UI types below.

### Changed

- `Vitreous.DevUI`: the types it uses internally are no longer public: `SseConnectionManager`, `SseSubscription`, `VitreousDevUIMiddleware`, `DevUISerializer`, `TraceContext`, `TracingBehavior<,>`, `NotificationTracingBehavior<>` and `StreamTracingBehavior<,>`. `AddVitreousDevUI`, `UseVitreousDevUI`, `MapVitreousDevUI`, `VitreousDevUIOptions`, `DevUIState`, `TraceStore` and the trace records stay public.

### Added

- README: a Versioning section (what 1.x promises and what it doesn't), and a link to the Agent tools guide.

---

## [0.9.0] - 2026-12-04

### Added

- `Vitreous.Agents` (preview, experimental API): commands and queries marked `[AgentTool]` become Microsoft.Extensions.AI `AIFunction`s that you can hand to Agent Framework or any `IChatClient`. A tool call binds the model's arguments to the message, sends it through `ISender` in a new DI scope, and returns the `Result` as JSON: the value on success, `{"error": code, "message": …}` on failure (with the field failures for a validation error), and a generic internal error when the handler throws, so the agent run goes on and exception details stay out of the model. The argument schema is built from the message type, with descriptions from `[Description]` or XML doc comments. Each tool has a risk level (`Read`, `Write`, `Destructive`; queries default to `Read` and commands to `Write`), and `Write` and `Destructive` tools need approval by default (`ApprovalRequiredAIFunction`, which Agent Framework turns into a `ToolApprovalRequestContent`). Handlers can read `AgentToolCall.Current` to tell an agent call from any other send. Without the source generator, register the tools with `AddVitreousAgentTools(assemblies)`, or one by one with `AddVitreousAgentCommand`/`AddVitreousAgentQuery`. The API is marked `[Experimental("VITAGENTS001")]` until it has been used by a real app, so it is not covered by the 1.0 API freeze.
- The source generator registers every `[AgentTool]` command and query from `AddVitreousHandlers()`, including the public ones in referenced projects, so the tools need no assembly scanning and work with Native AOT; call `AddVitreousAgentTools()` to get `IVitreousAgentTools`. It also passes the doc comments it reads at build time (the message's `<summary>`, a record's `<param>` tags, property summaries, also in nested records), so the tool and parameter descriptions work without an XML documentation file. The argument schema is still built at startup from your `JsonSerializerOptions`, so it always matches how the arguments are read. New diagnostics: VIT004 (the type cannot be an agent tool, for example a notification or an abstract type), VIT005 (two tools with the same name), VIT006 (a name models reject), and the warnings VIT007 (a tool with no description) and VIT008 (a parameter typed `object`, or a dictionary with non-string keys). The new `samples/Vitreous.Sample.Agents` sample runs an Agent Framework `HarnessAgent` that calls two handlers, one after an approval, published with Native AOT.
- Agent tool guardrails in `Vitreous.Agents`, checked in the tool around argument binding and the send, so every call goes through them, including calls with bad arguments and cache hits, whatever order the behaviors are registered in. Sends that are not agent tool calls are unchanged. **Audit:** each call writes an `AgentToolAuditEntry` (tool, call and run ids, the host's context values, the model's arguments with `[Sensitive]` values masked also in nested objects and arrays, outcome, error code, duration, cache hit, dry run) to every registered `IAgentToolAuditSink`, resolved from the call's DI scope. A sink that logs each call without its arguments (category `Vitreous.Agents.Audit`) is always registered, and a failing sink is logged without changing the tool output. **Budgets:** `VitreousAgentToolOptions.DefaultBudget` and `Budgets["tool_name"]` set `MaxCallsPerRun` (by the run id the host passes under `AgentToolCall.RunIdKey`) and `MaxCallsPerMinute`. A call over a limit does not run, and the model gets a `BUDGET_EXCEEDED` error as tool output so it can finish. **Dry runs:** `IVitreousAgentTools.PreviewAsync(FunctionCallContent)` runs a tool marked `[AgentTool(SupportsDryRun = true)]` with `AgentToolCall.Current.IsDryRun` set, so an approval screen can show what the call would do. Previews need no approval and do not count against budgets. The sample previews the call before approving it and prints the audit.
- Agent tool telemetry: each tool call gets a `vitreous agent_tool <name>` span on the `Vitreous` ActivitySource, with the OpenTelemetry GenAI attributes `gen_ai.tool.name`, `gen_ai.tool.call.id` and `gen_ai.tool.type`, plus `vitreous.agent.risk`, `.run_id`, `.dry_run`, `.outcome` and `.cache_hit`. Calls that fail are error spans. The dispatch span nests under it, and it nests under Agent Framework's `execute_tool` span, which this span does not replace. A `vitreous.agent_tool.calls` counter on the `Vitreous` meter counts calls by tool and outcome. The GenAI conventions are still in development, so these names may change with them.
- `Vitreous.DevUI` Agent view: each trace records the agent tool call it ran in (`ExecutionTrace.AgentTool`), including the sends its handler made. The new Agent filter groups traces by run and then by tool call, and a trace's Agent tab shows the tool, risk, call id, run id and dry run. Calls whose handler never ran (arguments that did not fit, or a call over its budget) appear too, with their arguments masked. `Vitreous.DevUI` now depends on `Vitreous.Agents`.
- `Vitreous.Agents.Mcp` (new package, experimental like `Vitreous.Agents`): `AddMcpServer().WithVitreousAgentTools()` serves the agent tools from a Model Context Protocol server (ModelContextProtocol 2.4), with the same names, descriptions, argument schemas and JSON output. The risk level becomes the `readOnlyHint`/`destructiveHint` tool annotations. Every call goes through the agent tool, so budgets, the audit and telemetry apply; the MCP session id is the run id and the request id is the call id. MCP has no approval round trip like Agent Framework's, so `McpApprovalMode` decides what happens to tools that need approval: `Elicit` (the default) asks the user through MCP elicitation, with the masked arguments and the dry-run preview, and refuses the call with `APPROVAL_REQUIRED` when the client cannot ask; `Exclude` leaves them out; `TrustClient` relies on the client's own confirmation and logs a warning for destructive tools. `Filter` picks the tools to serve.
- `VitreousAgentTool.MaskArguments(arguments)` returns a call's arguments with `[Sensitive]` values masked, for approval screens.
- `IVitreousAgentTools.ForRun(runId, items?, predicate?)` returns the tools for one agent run: every call carries the run id and your values, so budgets, the audit and traces group by run, and tools that need approval still ask.
- `vitreous-agent-tools` agent skill in the `Vitreous.Agents` package (and as the `vitreous-agents` plugin in the Claude Code marketplace): how to design commands and queries as agent tools, with names and descriptions written as prompts, bounded lists, the caller's identity from the app rather than the model, errors instead of exceptions, `[Sensitive]` on secrets and personal data, dry runs and budgets. In evals on a helpdesk app it raised the score from 8/10 to 10/10 with Sonnet 5.5 and from 5/10 to 10/10 with Haiku 5.5.
- `dotnet new vitreous-agent`: a chat assistant on Microsoft Agent Framework whose tools are Vitreous commands and queries, with approval in the console (with a dry-run preview), a budget and the audit log, and tests with a scripted model. Any OpenAI-compatible endpoint works (OpenAI, Azure OpenAI, Ollama). `--mcp` adds `dotnet run -- mcp`, which serves the same tools over MCP.
- `Vitreous.Agents.Mcp`: a session without an id (stdio) gets its own generated run id, so per-run budgets work there too.
- Docs: an [Agent tools](https://domduva.github.io/Vitreous/guides/agent-tools/) guide, `VIT004`–`VIT008` in the diagnostics reference, and `Vitreous.Agents` and `Vitreous.Agents.Mcp` in the API reference.

### Fixed

- `Vitreous.DevUI`: the tracing behavior set `VitreousContext.Current` to `null` after a dispatch instead of restoring the previous value. It now restores it and passes a cache hit up to it.
- `Vitreous.Caching`: a cache hit of a query sent from inside a handler marked the outer dispatch as a cache hit. `CachingBehavior` now hides `VitreousContext.Current` while the handler runs.

---

## [0.8.0] - 2026-12-04

### Added

- Agent skills in the `Vitreous` package: `vitreous-clean-architecture` (which layer each piece goes in, EF Core through `IAppDbContext` without repositories, the generator on the host only) and `vitreous-ddd` (aggregates that return `Result`, value objects, domain events published after `SaveChanges`). Copy them into your coding agent's folder with `dotnet-package-skills install`, or install them in Claude Code from the plugin marketplace in this repository: `/plugin marketplace add DomDuva/Vitreous`. In evaluations on layered solutions, agents with the skills followed the architecture on every check, and without them missed four or five of eleven. The `vitreous-clean` README shows the install commands. See [Coding agents](https://domduva.github.io/Vitreous/guides/coding-agents/).

### Changed

- Every package has an icon on nuget.org, the README shows the new logo, and the packages have clearer descriptions and tags: `Vitreous` is described as a source-generated mediator and MIT-licensed MediatR alternative for .NET 8, 9, 10 and 11, and tagged `mediatr`, `mediatr-alternative`, `native-aot`, `opentelemetry`, `clean-architecture` and `ddd`.
- The docs site is titled "Vitreous for .NET", has a social card for link previews, and serves `llms.txt`, `llms-full.txt` and `llms-small.txt` for coding agents.

---

## [0.7.0] - 2026-12-03

### Added

- `dotnet new vitreous-mvc` creates an ASP.NET Core MVC app, and `dotnet new vitreous-razor` a Razor Pages app, organized in vertical slices: a feature's handlers, controller and views, or pages, share one folder. A form binds straight to a command. On failure, `ModelState.AddErrors()` puts a validation error back on the form, and `ToErrorView()` renders any other error on an error page whose status code comes from `Error.Code`. Forms are protected by antiforgery tokens, and a successful post redirects (Post/Redirect/Get). Options: `--validation`, `--devui`, `--caching none|memory|redis` and `--tests`.
- `dotnet new vitreous-clean --host mvc` and `--host razor` put an MVC (`<Name>.Mvc`) or Razor Pages (`<Name>.Web`) app on top of the layers, to list, place and ship orders.
- `dotnet new vitreous-blazor` creates a Blazor Web App with interactive server rendering, in vertical slices: a feature's handlers and components share one folder. Components send through `ScopedSender`, an `ISender` that gives every message a DI scope of its own, because a circuit's scope lasts as long as the browser tab. On failure, `AddErrors()` puts a validation error on the `EditForm`, and `<ErrorView>` shows any other error with the status code `Error.Code` maps to. The tests use bUnit for the interactive pages. Options: `--validation`, `--devui`, `--caching none|memory|redis` and `--tests`.
- `dotnet new vitreous-grpc` creates an ASP.NET Core gRPC service in vertical slices. A stream query is a server-streaming call, and `ToRpcException()` maps `Error.Code` to a gRPC status with the validation failures as `google.rpc.BadRequest` field violations (the rich error model). Server reflection is on in Development, for grpcurl and Postman. Options: `--validation`, `--caching none|memory|redis` and `--tests`.
- `dotnet new vitreous-clean --host blazor` and `--host grpc` put a Blazor Web App (`<Name>.Blazor`) or a gRPC service (`<Name>.Grpc`) on top of the layers.
- `--database sqlite|postgres|sqlserver|mysql` on `vitreous-clean` and `vitreous-api` picks the EF Core provider (SQLite by default; MySQL through Oracle's `MySql.EntityFrameworkCore`). A server database comes with a `compose.yaml` that runs it locally, a connection string to match in `appsettings.Development.json`, and tests that run on it in a container through Testcontainers. The EF Core packages and the `dotnet-ef` tool, pinned in `.config/dotnet-tools.json`, follow the target framework. In Development the app applies its migrations at startup, or creates the database from the model until the project has its first migration. `vitreous-clean` gets an `Infrastructure.Tests` project: the mapping, the domain events and the concurrency token, on the chosen database.
- `--aspire` on `vitreous-api`, `vitreous-mvc`, `vitreous-razor`, `vitreous-blazor`, `vitreous-grpc` and `vitreous-clean` (any host but `console`) adds an Aspire AppHost and a ServiceDefaults project. `dotnet run --project src/<Name>.AppHost` starts the server database and Redis in containers instead of `compose.yaml`, passes their connection strings to the app, and opens the Aspire dashboard. `AddServiceDefaults()` subscribes to the `Vitreous` activity source and meters, so the dashboard shows a span for every command, query and notification under its request, and `vitreous.dispatch.duration`. The AppHost uses Aspire 17 on `net10.0` and `net11.0`, and Aspire 13.6, the last release for .NET 8 and 9, on `net8.0` and `net9.0`.

### Changed

- `dotnet new vitreous-api` stores the todos with EF Core (`AppDbContext`, SQLite by default) instead of in memory. With `--aot` they stay in memory, because EF Core isn't AOT-compatible.
- The web hosts and the worker of `vitreous-clean` prepare the database at startup in Development only (`MigrateDatabaseAsync()`, which replaces `EnsureDatabaseCreatedAsync()`). The console host still does it on every run.

---

## [0.6.0] - 2026-11-24

### Added

- `Vitreous.Templates`, a `dotnet new` template pack. `dotnet new vitreous-api` creates an ASP.NET Core minimal API organized in vertical slices, with a test project, for `net8.0`, `net9.0`, `net10.0` or `net11.0`. Options: `--validation` (`Vitreous.FluentValidation`), `--devui`, `--caching none|memory|redis`, `--tests` and `--aot` (Native AOT). Generated projects reference the Vitreous version the templates shipped with, or `--vitreous-version`. CI creates every template with each framework and the main option combinations, then builds it with warnings as errors and runs its tests. The AOT variant is also published and called over HTTP. See [Project templates](https://domduva.github.io/Vitreous/guides/templates/).
- `dotnet new vitreous-console` creates a command-line app on the .NET Generic Host: it sends each command or query from a scope, and a failed `Result` becomes an exit code. Options: `--validation` and `--tests`.
- `dotnet new vitreous-worker` creates a worker service: a `BackgroundService` polls on a `PeriodicTimer` and opens a scope per unit of work, survives failed and throwing handlers, stops cleanly, and is tested with a fake `TimeProvider`. Options: `--validation`, `--caching none|memory|redis` and `--tests`.
- `dotnet new vitreous-clean` creates a layered solution: Domain (an `Order` aggregate, value objects and domain events), Application (use cases on EF Core through an `IAppDbContext`), Infrastructure (EF Core with SQLite, which publishes the domain events after saving) and a host picked with `--host api|console|worker`. Its tests cover each layer, and the dependency rule between them. Options: `--validation`, `--devui` (API only), `--caching none|memory|redis` and `--tests`.
- Item templates, for a project that already uses Vitreous: `dotnet new vitreous-command`, `vitreous-query`, `vitreous-notification` and `vitreous-behavior`. `-n PlaceOrder` creates `PlaceOrder.cs` with `PlaceOrderCommand` and `PlaceOrderHandler`, in the namespace of the folder you run the command in. Options: `--result <type>` and `--validation` (command and query), `--handler false` (notification) and `--namespace`.

### Changed

- The samples no longer use repositories: handlers use EF Core directly, since a `DbContext` already is a unit of work and each `DbSet` a repository. `Vitreous.Sample`, `Vitreous.Sample.Caching` and `Vitreous.Sample.Redis` store orders through an `OrdersDbContext` on a SQLite in-memory database. In `Vitreous.Sample.DDD`, Application's handlers use an `IAppDbContext` that Infrastructure's `AppDbContext` implements, and `AppDbContext.SaveChangesAsync` publishes the saved entities' domain events (`IHasDomainEvents`), replacing `IOrderRepository` and `InMemoryOrderRepository`. `Vitreous.Sample.Aot` is unchanged.
- The README and docs examples use a `DbContext` instead of a repository, and the tutorial stores its orders with EF Core and SQLite.
- Every package's project URL (`PackageProjectUrl`, the "Project website" link on nuget.org) points at the documentation site, https://domduva.github.io/Vitreous/. The repository URL is unchanged.
- The README, which is also every package's nuget.org page, is now a short overview (packages, quick start, benchmarks) that links to the documentation site for everything else. The full guides moved to the site, along with a generated API reference.

## [0.5.1] - 2026-11-22

### Fixed

- `IPublisher.Publish` now dispatches on the notification's runtime type, as `Send` does for messages. A notification held as `INotification` or as a base type, such as an entry in an aggregate's list of domain events, used to reach no handlers, or only the base type's, because handlers were looked up by the type argument. The concrete type's handlers now run; if it has none, its nearest base class's; if neither has any, the type argument's, as before. A notification published as its own type is unaffected, and still allocates nothing. Fixed in both the generated dispatcher (`Vitreous.SourceGeneration`) and the reflection-based path (`Vitreous`, new internal `ReflectionPublisher`).
- `IPublisher.Publish` throws `ArgumentNullException` for a `null` notification instead of passing it to the handlers.

### Changed

- `samples/Vitreous.Sample.DDD` publishes the aggregate's domain events directly, without a `switch` on their type.

## [0.5.0] - 2026-11-22

### Added

- `Vitreous.FluentValidation`, a new package. `services.AddVitreousValidation()` registers `ValidationBehavior<,>` and `StreamValidationBehavior<,>`, which run each message's FluentValidation validators before the handler. A message that fails validation never reaches its handler, and the dispatch returns `Error.Validation` with the failures grouped by property name under `Extensions["failures"]`. Commands (including void commands), queries and stream queries are covered, and a message without a validator passes straight through. With `Vitreous.SourceGeneration` the behaviors are closed over each message, like other behaviors registered with `AddVitreousBehavior`. Depends on FluentValidation 12.2.0. Not marked AOT-compatible, because FluentValidation is not annotated for trimming.
- `samples/Vitreous.Sample.DDD` validates `CreateOrderCommand` with a FluentValidation validator, and `POST /orders` returns a validation problem with the failures per property.

### Documentation

- A "Migrating from MediatR" section in the README: the package swap, a table mapping each MediatR type to its Vitreous equivalent, the same feature written with both libraries, moving from exceptions to `Result`s gradually, and the behavior that differs (scoped handlers, `ValueTask`, build-time handler checks).

## [0.4.0] - 2026-11-22

### Added

- OpenTelemetry tracing and metrics in `Vitreous`, through `System.Diagnostics` with no new dependency. Subscribe to `VitreousTelemetry.ActivitySourceName` and `VitreousTelemetry.MeterName` (both `"Vitreous"`). Every command, query, stream and notification gets a span, and each notification handler gets a child span. A failed `Result` sets the span status to `Error`, with `Error.Code` recorded as `error.type`. Durations are recorded in the `vitreous.dispatch.duration` histogram. Nothing is recorded, and nothing extra is allocated, until a listener subscribes.
- `Vitreous.Caching` counts cache hits, misses and coalesced loads (`vitreous.cache.requests`) and invalidations (`vitreous.cache.invalidations`) on the `VitreousCachingTelemetry.MeterName` meter (`"Vitreous.Caching"`).
- The source generator routes dispatch through the new telemetry when the referenced `Vitreous` has it. With an older `Vitreous` it emits the previous dispatcher, so upgrading only the generator still compiles.
- Native AOT and trimming support. `Vitreous`, `Vitreous.Caching` and `Vitreous.Caching.Redis` are marked `IsAotCompatible`. The generated `AddVitreousHandlers()` now calls the new `AddVitreousGenerated(options)`, which registers everything `AddVitreous(options)` does except the reflection-based sender. With an older `Vitreous` the generator still calls `AddVitreous(options)`.
- `samples/Vitreous.Sample.Aot`, a Native AOT web API. CI publishes it on .NET 10 and .NET 11 and checks every endpoint.
- `services.AddVitreousBehavior(typeof(MyBehavior<,>), lifetime)` registers pipeline, stream and notification behaviors, open-generic or closed. With `Vitreous.SourceGeneration`, the generator emits each open-generic behavior closed over every message that satisfies its constraints, and `AddVitreousBehavior` registers those instead of the open generic. Under Native AOT, open-generic behaviors then work for void commands, value-type results and struct messages, which Microsoft.Extensions.DependencyInjection can't close at runtime. With an older `Vitreous` the generator emits no closed behaviors.

### Changed

- `AddVitreous()`, `AddVitreousHandlers(params Assembly[])`, `AddVitreousDevUI()`, `UseVitreousDevUI()` and `MapVitreousDevUI()` are marked `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`. Their behavior is unchanged, but trimmed and AOT apps now get IL2026/IL3050 warnings for them.
- `AddVitreousCaching()` and `AddVitreousRedisCaching()` register their behaviors with `AddVitreousBehavior`, so with the source generator they are registered closed over each message.
- `SystemTextJsonVitreousCacheSerializer` serializes through the `JsonTypeInfo` from the configured options, so a `JsonSerializerContext` set as the options' `TypeInfoResolver` is used without reflection. Options without a resolver still fall back to reflection, as before.

## [0.3.0] - 2026-11-20

### Added

- `net11.0` target for `Vitreous`, `Vitreous.Caching`, `Vitreous.Caching.Redis` and `Vitreous.DevUI`.
- The public API of the runtime packages is tracked with `Microsoft.CodeAnalysis.PublicApiAnalyzers`.
- CI builds a consumer app against the packed `Vitreous` and `Vitreous.SourceGeneration` packages on SDK 8.0.100, 9.0.100, 10.0.100 and 11.0.100, so a generator the compiler would skip (CS9057) fails the build.

### Fixed

- The source generator keeps nullable annotations in handler type arguments. A handler for `IQuery<IReadOnlyList<string?>>` was registered as `IQueryHandler<Q, IReadOnlyList<string>>`, which raised CS8631 in nullable-enabled projects.

### Changed

- Benchmarks are run on .NET 10 and .NET 11.

## [0.2.0] - 2026-11-19

### Breaking

- **Handlers default to `Scoped`** (`Vitreous`) — `ISender`/`IPublisher` are singletons only when `DefaultHandlerLifetime` is `Singleton`. Previously a transient or singleton handler was resolved from the root provider, so a scoped `DbContext` was shared by every request. Resolve the sender from a scope, or opt into `Singleton`.
- **Generated types are `internal`** (`Vitreous.SourceGeneration`) — `VitreousDispatcher` and `VitreousGeneratedServiceCollectionExtensions`, so projects that both run the generator no longer conflict (CS0121/CS0436).
- **`Error.Internal` no longer copies the exception message into `Extensions`** (`Vitreous`) — the exception is kept on the new `[JsonIgnore] Error.Exception` property instead.
- **Cache entries use a typed envelope** (`Vitreous.Caching`) — entries written by 0.1.x read as misses.
- **The DevUI is inactive outside Development** (`Vitreous.DevUI`) unless `VitreousDevUIOptions.Enabled = true`; the tracing behavior constructors changed.

### Fixed

- Dispatch by exact message type: a derived message with its own handler no longer goes to its base type's handler.
- `ParallelPublisher` starts every handler even if one throws synchronously, and no longer throws `NullReferenceException` when handlers are only canceled.
- `TakeStream(n)` no longer pulls an extra item from the source; `CollectStream` propagates cancellation.
- `default(Result)`/`default(Result<T>)` report `Error.Uninitialized` instead of a null `Error`; `Fail(null)` throws.
- VIT003 only checks async iterators (it fired on helpers where the attribute causes CS8424); VIT002 is reported at each duplicate handler.
- A Redis outage no longer makes every dispatch fail: the connection is resolved lazily, does not abort on connect failure, and fails fast while disconnected.
- Redis tag Sets expire with their longest-lived entry instead of growing forever; tag removal no longer blocks Redis.
- The source generator loads on every SDK that can build `net8.0` (from 8.0.100). It was built against Roslyn 4.14, so the .NET 8 SDK and the .NET 9 SDK before 9.0.300 skipped it with warning CS9057, and `AddVitreousHandlers()` threw at startup.
- DevUI: faulted streams are shown as failed, slow live clients are dropped instead of buffering without limit, and the browser keeps at most `TraceBufferCapacity` traces.

### Added

- `MapVitreousDevUI()` (supports `RequireAuthorization()`), masking of sensitive values in captured data (`RedactedPropertyNames`, `[Sensitive]`), exception details in DevUI errors, SSE heartbeats, and a strict CSP on the DevUI page.
- `IVitreousCacheSerializer`, `DefaultAbsoluteExpiration` and stampede protection (`EnableStampedeProtection`) for caching.
- `Result`/`Result<T>` equality.

### Performance

- Incremental source generator: edits that cannot change the output no longer re-run discovery or regenerate code.
- Generated dispatch is a single lookup per message type, with no boxing or async state machine; sends without behaviors allocate nothing.

---

## [0.1.1] - 2026-10-16

### Fixed

- **Source generator never ran when installed from NuGet** (`Vitreous.SourceGeneration`) — the generator DLL was packed under `lib/netstandard2.0/` instead of `analyzers/dotnet/cs/`, so the compiler never loaded it and `AddVitreousHandlers()` silently resolved to the reflection overload with no assemblies, registering nothing. The package is now a proper analyzer package (`DevelopmentDependency`, no `lib/` output). CI verifies the layout on every build.
- **Generated registration dropped notification handlers** (`Vitreous.SourceGeneration`) — notification handlers were emitted with `TryAddSingleton`, which keeps only the first handler per notification type. They are now registered with `TryAddEnumerable`, matching the reflection path.
- **Generated registration ignored `DefaultHandlerLifetime`** (`Vitreous.SourceGeneration`) — handlers were always singletons. The configured lifetime is now honoured, and `ISender`/`IPublisher`/`VitreousDispatcher` become scoped when handlers are scoped so scoped dependencies (e.g. `DbContext`) resolve correctly.
- **Generated code required `ImplicitUsings`** (`Vitreous.SourceGeneration`) — projects with implicit usings disabled failed to compile the generated files. Explicit `using` directives are now emitted.
- **Generated code could collide on nested type names** (`Vitreous.SourceGeneration`) — two nested message types sharing a simple name (e.g. `CreateOrder.Command` / `DeleteOrder.Command`) produced duplicate pattern variables. Variables are now index-based.
- **`VIT001` never fired for `record` messages** (`Vitreous.SourceGeneration`) — only `class` declarations were inspected, yet the documented message style is `record`. Classes, records and (record) structs are now scanned; record handlers are also discovered. Private nested handlers (which cannot be referenced from generated code) are skipped and reported as `VIT001` instead of breaking the build. Nested types in referenced assemblies are now traversed.
- **Generated class name clashed with the core class** (`Vitreous.SourceGeneration`) — the emitted `partial class VitreousServiceCollectionExtensions` shares its fully-qualified name with the core type and triggers CS0436 whenever either is referenced by name. The generated class is now `VitreousGeneratedServiceCollectionExtensions`; the `AddVitreousHandlers()` call site is unchanged.
- **Reflection sender resolved behaviors by interface, not concrete type** (`Vitreous`) — `IPipelineBehavior<ICommand<T>, T>` was requested instead of `IPipelineBehavior<MyCommand, T>`, so behaviors closed over a specific message type never ran and open-generic behaviors saw `ICommand`1` as the message name (breaking DevUI labels). `ReflectionSender` now builds and caches a strongly-typed dispatch delegate per message type; reflection is used once per type, not per call.
- **`AddVitreousHandlers()` with no assemblies registered nothing** (`Vitreous`) — it now throws an `InvalidOperationException` explaining that either `Vitreous.SourceGeneration` must be installed or assemblies must be passed. Assembly scanning also skips open generic types and tolerates `ReflectionTypeLoadException`.
- **Notifications were never traced** (`Vitreous.DevUI`) — `NotificationTracingBehavior<>` existed but was not registered by `AddVitreousDevUI()`. It is now inserted as the outermost notification behavior.
- **Handler log order was scrambled** (`Vitreous.DevUI`) — `TraceContext` used a `ConcurrentBag`, which has no ordering guarantee. Logs are now kept in insertion order.
- **Stream traces captured every item in memory** (`Vitreous.DevUI`) — long or infinite streams grew without bound. Capture is now limited by the new `VitreousDevUIOptions.MaxCapturedStreamItems` (default 100); the item count is still exact and the output notes how many items were not captured. A stream that faults mid-iteration is now reported as a failed `Closed` trace with the exception logged.
- **Inconsistent cache key format** (`Vitreous.Caching`, `Vitreous.Caching.Redis`) — the default `"vitreous:"` prefix produced `vitreous::key` with the `IDistributedCache` backend and `vitreous:key` with Redis. Both now use `CacheKeys.Combine`, which guarantees exactly one separator.
- **Redis registration failed late with an opaque DI error** (`Vitreous.Caching.Redis`) — `AddVitreousRedisCaching()` now throws immediately with a clear message when neither a connection string nor an `IConnectionMultiplexer` is available.
- **Solution did not build** — the sample/test projects pulled in `Microsoft.OpenApi` 2.0.0, which has a known vulnerability (NU1903) that `TreatWarningsAsErrors` turned into a build error. `Microsoft.AspNetCore.OpenApi` and `Scalar.AspNetCore` were bumped to patched versions.

### Added

- **CI workflow** — builds, tests, packs, and verifies the analyzer package layout on every push and pull request.
- **README quick start and troubleshooting sections**, plus an HTTP error-mapping example.
- **`CacheKeys.Combine`** (`Vitreous.Caching`) — public helper for building prefixed keys consistently.
- Tests covering the reflection registration path, generator handling of records/structs/nested/private types, notification/lifetime registration semantics, generated-code compilation, DevUI traces (including notifications and streams), and cache key formatting.

---

## [0.1.0] - 2026-05-21

### Added

- **Parallel notification fan-out** (`Vitreous`) — new `NotificationPublishStrategy` enum on `VitreousOptions`. Set `NotificationPublishStrategy = NotificationPublishStrategy.Parallel` to dispatch all `INotificationHandler<T>` instances concurrently via `Task.WhenAll`. Every handler runs to completion regardless of individual failures; all exceptions are collected and re-thrown as an `AggregateException`. Defaults to `Sequential` (existing fail-fast, in-order behaviour) — no breaking change. The source-generated `VitreousDispatcher` respects the option at runtime.

### Fixed

- **Notification handler registration** (`Vitreous`) — `INotificationHandler<T>` implementations were registered with `TryAddSingleton`, which silently ignored every handler after the first for a given notification type. Changed to `TryAddEnumerable`, ensuring all handlers are registered and invoked on `Publish`.
- **Assembly scanner missing stream query handlers** (`Vitreous`) — `IStreamQueryHandler<,>` was absent from the handler interface check in `AddVitreousHandlers(params Assembly[])`, causing stream query handlers to be silently skipped during reflection-based discovery.
- **`DefaultHandlerLifetime` not honoured** (`Vitreous`) — the `DefaultHandlerLifetime` option configured in `AddVitreous()` was not propagated to `AddVitreousHandlers(params Assembly[])`, so handlers were always registered as singletons regardless of the configured lifetime.
- **`TracingBehavior` category detection** (`Vitreous.DevUI`) — void commands (`ICommand`) were not recognised as commands by the tracing behavior; only `ICommand<TResult>` was checked. Both interfaces are now detected and `HandlerType` resolves correctly for each.
- **`Result<T>.Ok()` null guard** (`Vitreous`) — `Result<T>.Ok(null!)` previously succeeded silently, producing a success `Result` carrying a null value. It now throws `ArgumentNullException` immediately.
- **`TraceAdded` event subscription leak** (`Vitreous.DevUI`) — the SSE broadcast delegate was appended to `TraceAdded` on every new SSE connection without first removing any prior subscription from the same client, causing duplicate events to be broadcast after reconnection. The handler is now unconditionally removed before being added.
- **`TracingBehavior` ambient context not cleared on exception** (`Vitreous.DevUI`) — the `AsyncLocal` trace context was only cleared in the success path; an unhandled handler exception left it set for the remainder of the request. Clearing is now performed in a `finally` block.
- **Cache key prefix separator missing** (`Vitreous.Caching`) — entries written with a non-empty `KeyPrefix` were stored under `{prefix}{key}` instead of `{prefix}:{key}`, causing keys with the same suffix to collide across different prefix namespaces. A colon separator is now always inserted between prefix and key.

---

## [0.1.0-beta.3] - 2026-05-12

### Added

- **Stream queries** (`IStreamQuery<TResult>`) — new message kind for lazy, pull-based sequences of items produced over time. Dispatched via `ISender.CreateStream<TResult>()`, which returns a `Result<IAsyncEnumerable<TResult>>` so that setup failures (validation, authorization) can be signalled before any item is produced.

- **`IStreamQueryHandler<TQuery, TResult>`** — handler interface for stream queries. The `Result` wrapper on the return type decouples setup from item production; once the stream is open, items flow as plain `TResult` values.

- **`StreamQueryHandler<TQuery, TResult>`** — optional abstract base class that eliminates the mandatory two-method split imposed by C#'s `yield return` / `ValueTask` restrictions. Override the single `Stream()` method and use `yield return` freely; the base class wraps the sequence in a successful `Result` automatically. Override `Handle()` to add validation before item production.

- **`IStreamPipelineBehavior<TMessage, TResult>`** and **`StreamQueryHandlerDelegate<TMessage, TResult>`** — stream-specific pipeline middleware. Behaviors run before the stream is opened and can short-circuit with a failure `Result` without producing any items. Register as open-generic services analogous to `IPipelineBehavior<,>`.

- **`StreamQueryExtensions`** (`Vitreous` core) — ergonomic helpers for `ISender` and `Result<IAsyncEnumerable<T>>`:
  - `CollectStream` — opens the stream and eagerly buffers all items into a `List<T>`; mid-stream exceptions are captured and returned as `Error.Internal`
  - `MapStream` — lazy per-item projection (equivalent to LINQ `Select`); no buffering
  - `FilterStream` — lazy predicate filtering (equivalent to LINQ `Where`); no buffering
  - `TakeStream` — lazy truncation after `n` items (equivalent to LINQ `Take`); no buffering
  - All helpers propagate a failure `Result` through untouched without opening the stream.

- **Source generator — `VIT003`** (`Vitreous.SourceGeneration`) — new warning emitted when a private `IAsyncEnumerable`-returning iterator method inside a stream query handler is missing `[EnumeratorCancellation]` on its `CancellationToken` parameter. Callers using `.WithCancellation(ct)` cannot cancel mid-stream without this attribute. `VIT001` (no handler) and `VIT002` (duplicate handler) now also cover stream query types in addition to commands and queries.

- **DevUI — live streaming traces** (`Vitreous.DevUI`) — `StreamTracingBehavior<,>` and `TracedAsyncEnumerable<T>` wrap every stream dispatch automatically. Two SSE events are emitted per dispatch: `Opened` (stream started) and `Closed` (stream completed or faulted). The dashboard merges these into a single row showing a pulsing **STREAMING** status badge with a live ticking duration counter while the stream is open; on close, the counter freezes and the final item count and serialized output are available in dedicated tabs.

### Fixed

- README NuGet badge labels were inconsistent across packages; corrected for clarity and uniformity.

---

## [0.1.0-beta.2] - 2026-05-06

### Changed

- **`PipelineExecutor`** — Added allocation-free fast paths for commands, queries, and notifications when no pipeline behaviors are registered. Skips `Reverse()` and delegate-chain construction entirely, reducing overhead in the zero-behavior case.
- **`PipelineExecutor`** — Void command dispatch (`ExecuteVoid`) now uses a non-async fast path when no behaviors are registered, eliminating `Unit` boxing and async state machine overhead.
- **`SequentialPublisher`** — Eliminates the `.ToArray()` re-allocation on `GetServices` results by using the DI container's backing array directly. Adds fast paths for the no-handler case (`ValueTask.CompletedTask` returned immediately, skipping behavior resolution), single-handler/no-behavior case (handler's `ValueTask` returned directly), and multi-handler/no-behavior case (skips delegate chain construction).

---

## [0.1.0-beta.1] - 2026-05-02

### Added

- **Core mediator** (`Vitreous`) — source-generated, zero-reflection command/query/notification dispatcher with a first-class `Result<T>` type. Supports .NET 8, .NET 9, and .NET 10.
- **Source generator** (`Vitreous.SourceGeneration`) — Roslyn incremental generator that emits `VitreousDispatcher` and `AddVitreousHandlers()` at build time. Fully AOT-compatible.
  - `VIT001` warning when a command or query type has no handler registered.
  - `VIT002` error when a command or query type has more than one handler (ambiguous dispatch).
- **Developer UI** (`Vitreous.DevUI`) — embedded real-time observability dashboard over Server-Sent Events. Captures timing, serialized input/output, cache-hit status, and handler logs per dispatch.
- **Caching** (`Vitreous.Caching`) — `IDistributedCache`-backed pipeline behaviors for query result caching and command-driven cache invalidation.
- **Redis caching** (`Vitreous.Caching.Redis`) — Redis backend with atomic, Lua-script-based tag invalidation for bulk cache eviction.

