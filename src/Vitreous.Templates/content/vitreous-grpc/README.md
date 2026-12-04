# VitreousGrpc.1

An ASP.NET Core gRPC service built with [Vitreous](https://domduva.github.io/Vitreous/). Its code is organized in **vertical slices**: each feature keeps its messages, handlers and service in one folder, so you read, change or delete a feature in one place.

## Layout

```text
src/VitreousGrpc.1/
  Program.cs                  service registration, the pipeline behaviors, and the gRPC services
  Protos/todos.proto          the contract: the TodoService calls and their messages
  Common/                     code every feature shares
    RpcErrorExtensions.cs     turns an Error into the status code and details a client receives
    RpcInput.cs               reads the ids that protobuf carries as text
  Features/
    Todos/                    one feature: messages, handlers and the service
<!--#if (UseValidation) -->
      CreateTodo.cs           command + validator + handler
<!--#else -->
      CreateTodo.cs           command + handler
<!--#endif -->
<!--#if (UseCaching) -->
      GetTodo.cs              cached query
<!--#else -->
      GetTodo.cs              query
<!--#endif -->
      ListTodos.cs            stream query, sent as a server-streaming call
      CompleteTodo.cs         command without a result, publishes TodoCompleted
      TodoCompleted.cs        notification and its handler
      TodoStore.cs            in-memory storage
      TodoGrpcService.cs      implements TodoService: sends the messages and maps their Result
<!--#if (UseAspire) -->
src/VitreousGrpc.1.AppHost/         runs the app for development and opens the Aspire dashboard
src/VitreousGrpc.1.ServiceDefaults/ OpenTelemetry, health checks and resilience for the app
<!--#endif -->
<!--#if (tests) -->
tests/                        service tests (WebApplicationFactory and the generated client) and handler tests
<!--#endif -->
```

## Run it

```sh
<!--#if (UseAspire) -->
dotnet run --project src/VitreousGrpc.1.AppHost
<!--#else -->
dotnet run --project src/VitreousGrpc.1
<!--#endif -->
```

The service speaks HTTP/2 without TLS, which is what `"Protocols": "Http2"` in `appsettings.json` asks of Kestrel. In Development it also answers server reflection, so [grpcurl](https://github.com/fullstorydev/grpcurl) and Postman can call it without the `.proto`:

```sh
grpcurl -plaintext localhost:5080 list
grpcurl -plaintext -d '{"title":"Write the first feature"}' localhost:5080 todos.TodoService/CreateTodo
grpcurl -plaintext -d '{}' localhost:5080 todos.TodoService/ListTodos
```
<!--#if (caching == "redis") -->

<!--#if (UseAspire) -->
Queries are cached in Redis, which the AppHost runs in a container. When Redis is down, queries still run, without the cache.
<!--#else -->
Queries are cached in Redis. Start one locally first with `docker compose up -d`. The connection string is in `appsettings.Development.json`. When Redis is down, queries still run, without the cache.
<!--#endif -->
<!--#endif -->

<!--#if (UseAspire) -->

<!--#if (caching == "redis") -->
`src/VitreousGrpc.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts Redis in a container (Docker must be running), passes its connection string to the app, then starts the app and opens the Aspire dashboard.
<!--#else -->
`src/VitreousGrpc.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts the app and opens the Aspire dashboard.
<!--#endif -->

The dashboard lists the app with its address and console logs. Its **Traces** page shows a span for every command, query and notification under the request that sent it, such as `vitreous command CreateTodoCommand`, and its **Metrics** page shows `vitreous.dispatch.duration`. Vitreous reports them through `System.Diagnostics`, and `AddServiceDefaults()` (`src/VitreousGrpc.1.ServiceDefaults`) subscribes to its `Vitreous` activity source and meter.

`dotnet run --project src/VitreousGrpc.1` still runs the app on its own, without the dashboard.
<!--#if (!Aspire17) -->

The AppHost uses Aspire 13.6, the last release that runs on .NET 8 and 9. From .NET 10 on, the templates use the current Aspire.
<!--#endif -->
<!--#endif -->

There is no developer UI (`Vitreous.DevUI`): a browser can't speak HTTP/2 without TLS. To add it, give Kestrel a second endpoint for HTTP/1.1 in `appsettings.json` (`Kestrel:Endpoints`, one with `"Protocols": "Http2"` and one with `"Http1"`), then call `AddVitreousDevUI()` and `MapVitreousDevUI()` as the other Vitreous templates do.

## How a Result becomes a reply

Handlers know nothing about gRPC. They are the same as in an API: only the service changes.

- Success: the service maps the result to the reply message. A stream query is a server-streaming call, and each item is written as soon as it is read.
- Any error: `throw error.ToRpcException()`. `Error.Code` picks the status code: `VALIDATION` is `InvalidArgument`, `NOT_FOUND` is `NotFound`, `CONFLICT` is `FailedPrecondition`.
- A validation error also lists its failures per field, with the gRPC [rich error model](https://grpc.io/docs/guides/error/#richer-error-model): a `google.rpc.BadRequest` in the `grpc-status-details-bin` trailer. A .NET client reads it with `exception.GetRpcStatus()?.GetDetail<BadRequest>()` (Grpc.StatusProto).

The handlers take C# records, not the generated messages, so the `.proto` can change without touching them.
<!--#if (tests) -->

## Test it

```sh
dotnet test
```

The service tests call the app in memory through the generated client. The `.proto` is compiled with `GrpcServices="Both"` for that: the client lives next to the service, so the test project doesn't compile the same messages a second time.
<!--#endif -->

## Add a feature

1. Add a folder under `Features/`, or a file to an existing one.
2. Create the message and its handler in that folder, with an item template or by hand:

   ```sh
   cd src/VitreousGrpc.1/Features/Orders
   dotnet new vitreous-command -n PlaceOrder --result Guid
   dotnet new vitreous-query -n GetOrder
   ```

   The handler throws until you write it, and the namespace follows the folder.
<!--#if (UseValidation) -->
   Add `--validation` for a validator.
<!--#endif -->

3. Add the call and its messages to a `.proto` in `Protos/` (a new file also needs a `<Protobuf>` item in the project file), then override it in a service class in the folder, and map that class with `app.MapGrpcService<T>()`.

The source generator registers new handlers at build time, so there is nothing else to add to `Program.cs`.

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
- [gRPC services with ASP.NET Core](https://learn.microsoft.com/aspnet/core/grpc/)
