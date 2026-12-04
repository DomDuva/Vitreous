---
title: Mapping errors to HTTP status codes
description: One extension method that turns a Result into an HTTP response, with the status code chosen from Error.Code.
sidebar:
  label: HTTP error mapping
  order: 6
---

Handlers know nothing about HTTP: they return an `Error`, and its `Code` decides the status code. Put that decision in one extension method, so every endpoint answers the same way. The [project templates](/Vitreous/guides/templates/) ship this same file.

```csharp
// ResultHttpExtensions.cs
using Vitreous;

public static class ResultHttpExtensions
{
    public static IResult ToHttpResult<T>(this Result<T> result, Func<T, IResult> onSuccess) =>
        result.Match(onSuccess, ToProblem);

    public static IResult ToHttpResult(this Result result, Func<IResult> onSuccess) =>
        result.Match(onSuccess, ToProblem);

    public static IResult ToProblem(this Error error)
    {
        // Validation errors carry their messages per property, which ValidationProblem returns as "errors".
        if (error.Extensions?.GetValueOrDefault("failures") is IReadOnlyDictionary<string, string[]> failures)
            return Results.ValidationProblem(failures.ToDictionary(), detail: error.Message);

        return Results.Problem(
            title:      error.Code,
            detail:     error.Message,
            statusCode: error.Code switch
            {
                "VALIDATION"   => StatusCodes.Status400BadRequest,
                "NOT_FOUND"    => StatusCodes.Status404NotFound,
                "UNAUTHORIZED" => StatusCodes.Status401Unauthorized,
                "CONFLICT"     => StatusCodes.Status409Conflict,
                _              => StatusCodes.Status500InternalServerError,
            });
    }
}
```

Each endpoint then says only what a success looks like:

```csharp
app.MapPost("/orders", async (CreateOrderCommand command, ISender sender, CancellationToken ct) =>
    (await sender.Send(command, ct)).ToHttpResult(id => Results.Created($"/orders/{id}", new { id })));

app.MapGet("/orders/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
    (await sender.Send(new GetOrderQuery(id), ct)).ToHttpResult(order => Results.Ok(order)));

app.MapDelete("/orders/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
    (await sender.Send(new DeleteOrderCommand(id), ct)).ToHttpResult(() => Results.NoContent()));
```

Failures become [Problem Details](https://www.rfc-editor.org/rfc/rfc9457), the standard JSON shape for HTTP errors, which ASP.NET Core and most clients understand:

```json
{ "title": "NOT_FOUND", "status": 404, "detail": "Order 3f2c... not found." }
```

The codes come from the `Error` factories. See [Error type](/Vitreous/concepts/results-and-errors/#error-type). A validation failure with messages per property is a 400 with an `errors` object. See [Validation](/Vitreous/guides/validation/).

`.ToDictionary()` is there for .NET 8, whose `ValidationProblem` takes an `IDictionary`. On .NET 9 and later you can pass `failures` as is. In MVC, Razor Pages, Blazor and gRPC the templates map the same codes to a view, a page, a component and a gRPC status. See [Project templates](/Vitreous/guides/templates/).
