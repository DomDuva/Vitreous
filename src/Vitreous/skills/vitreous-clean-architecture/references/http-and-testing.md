# HTTP error mapping and tests

## Map `Error.Code` to a response in one place

Handlers know nothing about HTTP. Put this file in the web project (the Vitreous project templates ship the same one) and have every endpoint say only what a success looks like.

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

```csharp
app.MapGet("/products/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
    (await sender.Send(new GetProductQuery(id), ct)).ToHttpResult(product => Results.Ok(product)));

app.MapDelete("/products/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
    (await sender.Send(new DeleteProductCommand(id), ct)).ToHttpResult(() => Results.NoContent()));
```

`.ToDictionary()` is needed on .NET 8, whose `ValidationProblem` takes an `IDictionary`. In MVC, return a view or `ModelState` errors from the same `Error.Code` switch; in gRPC, throw an `RpcException` with the matching `StatusCode`.

## Tests

Most tests are **handler tests**: a handler is a plain class, so construct it with its dependencies, call `Handle` and assert on the `Result`. No DI, no Vitreous registration.

```csharp
[Fact]
public async Task An_unknown_product_is_not_found()
{
    await using var db = TestDb.Create();               // e.g. SQLite in memory with an open connection
    var handler = new GetProductHandler(db);

    var result = await handler.Handle(new GetProductQuery(Guid.NewGuid()));

    Assert.True(result.IsFailure);
    Assert.Equal("NOT_FOUND", result.Error.Code);
}
```

A few **endpoint tests** per feature check the wiring (routing, generated dispatcher, behaviors, validation, database) with `WebApplicationFactory<Program>` from `Microsoft.AspNetCore.Mvc.Testing` (use the major version of your .NET, e.g. `--version '10.*'`). Add `public partial class Program { }` at the end of `Program.cs`.

To test a behavior alone, construct it and pass a `next` delegate: `(message, ct) => new(Result<Guid>.Ok(Guid.NewGuid()))`. `Result<T>.Ok(value)` and `Result<T>.Fail(error)` build results explicitly where the implicit conversion doesn't apply, such as in a lambda.

Docs: https://domduva.github.io/Vitreous/getting-started/testing/
