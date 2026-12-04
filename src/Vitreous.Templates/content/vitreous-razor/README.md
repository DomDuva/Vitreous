# VitreousRazor.1

An ASP.NET Core Razor Pages app built with [Vitreous](https://domduva.github.io/Vitreous/). Its code is organized in **vertical slices**: each feature keeps its messages, handlers and pages in one folder, so you read, change or delete a feature in one place.

## Layout

```text
src/VitreousRazor.1/
  Program.cs                  service registration, the pipeline behaviors, and where pages are found
  Common/                     code every feature shares
    ModelStateExtensions.cs   puts a validation error back on the form
    ErrorViewModel.cs         shows any other error on the error page, with its status code
  Features/                   the pages' root folder: Features/Todos/Create.cshtml is /Todos/Create
    Todos/                    one feature: messages, handlers and pages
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
      Index, Details, Create  the pages and their page models
    Errors/                   the error page for exceptions and unknown addresses
    Shared/                   the layout and the error view
  wwwroot/                    static files
<!--#if (UseAspire) -->
src/VitreousRazor.1.AppHost/         runs the app for development and opens the Aspire dashboard
src/VitreousRazor.1.ServiceDefaults/ OpenTelemetry, health checks and resilience for the app
<!--#endif -->
<!--#if (tests) -->
tests/                        page tests (WebApplicationFactory) and handler tests
<!--#endif -->
```

## Run it

```sh
<!--#if (UseAspire) -->
dotnet run --project src/VitreousRazor.1.AppHost
<!--#else -->
dotnet run --project src/VitreousRazor.1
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
`src/VitreousRazor.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts Redis in a container (Docker must be running), passes its connection string to the app, then starts the app and opens the Aspire dashboard.
<!--#else -->
`src/VitreousRazor.1.AppHost` is the [Aspire](https://aspire.dev) AppHost. It starts the app and opens the Aspire dashboard.
<!--#endif -->

The dashboard lists the app with its address and console logs. Its **Traces** page shows a span for every command, query and notification under the request that sent it, such as `vitreous command CreateTodoCommand`, and its **Metrics** page shows `vitreous.dispatch.duration`. Vitreous reports them through `System.Diagnostics`, and `AddServiceDefaults()` (`src/VitreousRazor.1.ServiceDefaults`) subscribes to its `Vitreous` activity source and meter.

`dotnet run --project src/VitreousRazor.1` still runs the app on its own, without the dashboard.
<!--#if (!Aspire17) -->

The AppHost uses Aspire 13.6, the last release that runs on .NET 8 and 9. From .NET 10 on, the templates use the current Aspire.
<!--#endif -->
<!--#endif -->

## How a Result becomes a page

Handlers know nothing about Razor Pages. They are the same as in an API: only the page model changes.

- Success: the handler method shows the page, or redirects after a post (Post/Redirect/Get), so a refresh doesn't post the form again.
- A validation error: `ModelState.AddErrors(error, prefix: nameof(Input))` puts its messages on the form fields, and the page shows the form again.
- Any other error: `error.ToErrorView(ViewData)` renders the error page, and `Error.Code` picks the status code (`NOT_FOUND` is a 404).

Razor Pages check the antiforgery token of every form post. The form tag helper writes it.
<!--#if (tests) -->

## Test it

```sh
dotnet test
```
<!--#endif -->

## Add a feature

1. Add a folder under `Features/`, or a file to an existing one.
2. Create the message and its handler in that folder, with an item template or by hand:

   ```sh
   cd src/VitreousRazor.1/Features/Orders
   dotnet new vitreous-command -n PlaceOrder --result Guid
   dotnet new vitreous-query -n GetOrder
   ```

   The handler throws until you write it, and the namespace follows the folder.
<!--#if (UseValidation) -->
   Add `--validation` for a validator.
<!--#endif -->

3. Add a page to the folder that sends the message: `dotnet new page -n Place --namespace VitreousRazor._1.Features.Orders`.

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
