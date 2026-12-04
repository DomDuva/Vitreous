# VitreousBlazor.1

A Blazor Web App built with [Vitreous](https://domduva.github.io/Vitreous/), with interactive server rendering. Its code is organized in **vertical slices**: each feature keeps its messages, handlers and components in one folder, so you read, change or delete a feature in one place.

## Layout

```text
src/VitreousBlazor.1/
  Program.cs                  service registration, the pipeline behaviors, and the render modes
  _Imports.razor              usings for every component
  Common/                     code every feature shares
    ScopedSender.cs           sends each message in a DI scope of its own (see below)
    ValidationMessageStoreExtensions.cs  puts a validation error back on an EditForm
  Components/                 the app shell
    App.razor, Routes.razor   the HTML page and the router
    ErrorView.razor           shows an Error, with the status code its Error.Code maps to
    Layout/                   the layout
    Pages/Error.razor         the error page for exceptions and unknown addresses
  Features/
    Todos/                    one feature: messages, handlers and components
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
      ListTodos.cs            query
      CompleteTodo.cs         command without a result, publishes TodoCompleted
      TodoCompleted.cs        notification and its handler
      TodoStore.cs            in-memory storage
      Index.razor             the list, a static page
      Create.razor            the form, interactive
      Details.razor           a todo and its "Mark as done" button, interactive
  wwwroot/                    static files
<!--#if (UseAspire) -->
src/VitreousBlazor.1.AppHost/         runs the app for development and opens the Aspire dashboard
src/VitreousBlazor.1.ServiceDefaults/ OpenTelemetry, health checks and resilience for the app
<!--#endif -->
<!--#if (tests) -->
tests/                        component tests (bUnit), page tests (WebApplicationFactory) and handler tests
<!--#endif -->
```

## Run it

```sh
<!--#if (UseAspire) -->
dotnet run --project src/VitreousBlazor.1.AppHost
<!--#else -->
dotnet run --project src/VitreousBlazor.1
<!--#endif -->
```

<!--#if (UseDevUI) -->
Then add a todo. `/vitreous` opens the developer UI, which shows a live trace of every command and query.
<!--#endif -->
<!--#if (caching == "redis") -->

<!--#if (UseAspire) -->
Queries are cached in Redis, which the AppHost runs in a container. When Redis is down, queries still run, without the cache.
<!--#else -->
Queries are cached in Redis. Start one locally first with `docker compose up -d`. The connection string is in `appsettings.Development.json`. When Redis is down, queries still run, without the cache.
<!--#endif -->
<!--#endif -->
<!--#if (UseAspire) -->

<!--#if (caching == "redis") -->
`src/VitreousBlazor.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts Redis in a container (Docker must be running), passes its connection string to the app, then starts the app and opens the Aspire dashboard.
<!--#else -->
`src/VitreousBlazor.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts the app and opens the Aspire dashboard.
<!--#endif -->

The dashboard lists the app with its address and console logs. Its **Traces** page shows a span for every command, query and notification under the request that sent it, such as `vitreous command CreateTodoCommand`, and its **Metrics** page shows `vitreous.dispatch.duration`. Vitreous reports them through `System.Diagnostics`, and `AddServiceDefaults()` (`src/VitreousBlazor.1.ServiceDefaults`) subscribes to its `Vitreous` activity source and meter.

`dotnet run --project src/VitreousBlazor.1` still runs the app on its own, without the dashboard.
<!--#if (!Aspire17) -->

The AppHost uses Aspire 13.6, the last release that runs on .NET 8 and 9. From .NET 10 on, the templates use the current Aspire.
<!--#endif -->
<!--#endif -->

## Static and interactive pages

The server renders every page to HTML first. A page without a render mode stays static, like a Razor Page: the todo list only shows links, so it needs nothing more. A page with `@rendermode InteractiveServer` then connects to the server over a WebSocket, the circuit, and runs its event handlers there: the create form shows its errors and "Mark as done" updates the page, without a page load.

Interactive pages render twice: once for the first HTML, and again when the circuit connects. Their `OnParametersSetAsync` sends the query both times.

## Send through ScopedSender

A circuit lives as long as the browser tab, and so does its DI scope. An `ISender` injected into an interactive component would resolve the handlers once for the whole tab, and with them every scoped dependency, such as a DbContext, which would then serve every click, two of them at once on a double click. Components inject `ScopedSender` instead: it sends each message in a new scope, the way each HTTP request gets one, and disposes it when the message is handled.

## How a Result becomes a page

Handlers know nothing about Blazor. They are the same as in an API: only the component changes.

- Success: the component shows the value, or navigates to the next page.
- A validation error: `messages.AddErrors(error, model)` puts its messages on the `EditForm`, next to the fields of the same name and in its `ValidationSummary`. The form edits a class of its own, because `@bind` needs properties it can set and a command is immutable.
- Any other error: `<ErrorView Error="error" />` shows it, and `Error.Code` picks the status code of the first response (`NOT_FOUND` is a 404).
<!--#if (tests) -->

## Test it

```sh
dotnet test
```

The component tests render the interactive pages with [bUnit](https://bunit.dev), click and submit, and use the app's own services, so the messages go through the real dispatcher and handlers.
<!--#endif -->

## Add a feature

1. Add a folder under `Features/`, or a file to an existing one.
2. Create the message and its handler in that folder, with an item template or by hand:

   ```sh
   cd src/VitreousBlazor.1/Features/Orders
   dotnet new vitreous-command -n PlaceOrder --result Guid
   dotnet new vitreous-query -n GetOrder
   ```

   The handler throws until you write it, and the namespace follows the folder.
<!--#if (UseValidation) -->
   Add `--validation` for a validator.
<!--#endif -->

3. Add a component with an `@page` directive to the folder that sends the message through `ScopedSender`: `dotnet new razorcomponent -n Place`.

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
