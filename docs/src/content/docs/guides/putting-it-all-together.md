---
title: Putting it all together
description: A Program.cs that registers the mediator, a behavior, validation, caching and the developer UI.
sidebar:
  order: 7
---

This `Program.cs` uses every package: the generated handler registration, a behavior of your own, validation, caching and the developer UI. Each piece has its own page, linked below.

```csharp
using FluentValidation;          // AddValidatorsFromAssemblyContaining
using Vitreous;                  // AddVitreousHandlers, AddVitreousBehavior
using Vitreous.Abstractions;     // ISender
using Vitreous.Caching;          // AddVitreousCaching
using Vitreous.DevUI.Extensions; // AddVitreousDevUI, MapVitreousDevUI
using Vitreous.FluentValidation; // AddVitreousValidation

var builder = WebApplication.CreateBuilder(args);

// Every handler in the app, found at build time
builder.Services.AddVitreousHandlers();

// Behaviors run in the order they are registered, the first one outermost
builder.Services.AddVitreousBehavior(typeof(LoggingBehavior<,>), ServiceLifetime.Singleton);

// Validation before caching, so invalid queries never reach the cache
builder.Services.AddVitreousValidation();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

// Caching: a cache store, then the caching behaviors
builder.Services.AddDistributedMemoryCache();
builder.Services.AddVitreousCaching();
// or, with Redis (Vitreous.Caching.Redis, instead of both lines above):
// builder.Services.AddVitreousRedisCaching(options =>
//     options.ConnectionString = builder.Configuration.GetConnectionString("Redis"));

// Developer UI: on in Development only, and costs nothing elsewhere
builder.Services.AddVitreousDevUI();

var app = builder.Build();

app.MapVitreousDevUI(); // /vitreous

app.MapPost("/orders", async (CreateOrderCommand command, ISender sender, CancellationToken ct) =>
    (await sender.Send(command, ct)).ToHttpResult(id => Results.Created($"/orders/{id}", new { id })));

app.MapGet("/orders/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
    (await sender.Send(new GetOrderQuery(id), ct)).ToHttpResult(order => Results.Ok(order)));

app.Run();
```

`LoggingBehavior` is the one from [Build your first feature](/Vitreous/getting-started/first-feature/), and `ToHttpResult()` the method from [Mapping errors to HTTP status codes](/Vitreous/guides/http-error-mapping/). The other pieces: [Pipeline behaviors](/Vitreous/concepts/pipeline-behaviors/), [Validation](/Vitreous/guides/validation/), [Caching](/Vitreous/guides/caching/) and [Developer UI](/Vitreous/guides/developer-ui/).

The [`vitreous-api` template](/Vitreous/guides/templates/#vitreous-api) creates a project wired up like this, with tests: `dotnet new vitreous-api -n Shop --caching memory` (validation and the developer UI are on by default).
