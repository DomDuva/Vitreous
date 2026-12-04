---
title: OpenTelemetry
description: Traces and metrics for every dispatch through System.Diagnostics, with no extra package.
sidebar:
  order: 3
  badge:
    text: 0.4.0+
    variant: note
---

[OpenTelemetry](https://opentelemetry.io/docs/languages/dotnet/) is the standard way to collect traces (which operations ran, nested inside each other, and how long each took) and metrics from an app and send them to a tool such as Jaeger, Grafana or the [Aspire dashboard](https://aspire.dev). Vitreous reports every dispatch through .NET's built-in `System.Diagnostics` types, so it needs no Vitreous package of its own.

To collect and export the data, add the OpenTelemetry packages for your app, e.g. with an OTLP exporter, which most tools accept:

```sh
dotnet add package OpenTelemetry.Extensions.Hosting
dotnet add package OpenTelemetry.Exporter.OpenTelemetryProtocol
```

Then subscribe to the Vitreous activity source and meters:

```csharp
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Vitreous;

builder.Services.AddOpenTelemetry()
    .WithTracing(t => t
        .AddSource(VitreousTelemetry.ActivitySourceName) // "Vitreous"
        .AddOtlpExporter())
    .WithMetrics(m => m
        .AddMeter(VitreousTelemetry.MeterName)           // "Vitreous"
        .AddOtlpExporter());
```

With `Vitreous.Caching` or `Vitreous.Caching.Redis`, also add its meter: `.AddMeter(VitreousCachingTelemetry.MeterName)` (`"Vitreous.Caching"`, in the `Vitreous.Caching` namespace).

Nothing is recorded until a listener subscribes. With no listener, a dispatch takes the same path as before and still allocates nothing. With a listener that records every span and measurement, a send costs about 0.7 µs and 576 B more (.NET 11, `TelemetryBenchmarks`), most of it the `Activity` itself.

## Spans

Spans are `ActivityKind.Internal`, a child of the current span, e.g. the ASP.NET Core request.

| Span name | Started by |
|---|---|
| `vitreous command {Message}` | `Send(ICommand<T>)`, `Send(ICommand)` |
| `vitreous query {Message}` | `Send(IQuery<T>)` |
| `vitreous stream {Message}` | `CreateStream(...)`. Ends when the stream's enumerator is disposed |
| `vitreous publish {Notification}` | `Publish(...)` |
| `vitreous handle {Handler}` | each notification handler, as a child of the publish span |
| `vitreous agent_tool {tool}` | each [agent tool](/Vitreous/guides/agent-tools/#tracing) call, as the parent of its dispatch span |

| Tag | Value |
|---|---|
| `vitreous.message.type` | full name of the message type |
| `vitreous.message.kind` | `command`, `query`, `stream` or `notification` |
| `vitreous.dispatch.outcome` | `success`, `failure` (a failed `Result`), `exception` or `canceled` |
| `error.type` | `Error.Code` for a failed `Result`, the exception's full type name for an exception |
| `vitreous.handler.type` | full name of the handler type (handler spans only) |
| `vitreous.stream.items` | items the stream produced (stream spans only) |
| `vitreous.cache.hit` | `true` when `CachingBehavior` served the result from cache |

- A failed `Result` sets the span status to `Error`, with `Error.Message` as the description. The span records only `Error.Code`, never `Error.Extensions` or the message payload.
- An exception sets the status to `Error` and adds an `exception` event, then propagates unchanged. A cancellation requested by the caller's token is not an error.
- The handler runs with the dispatch span as `Activity.Current`, so the spans it starts (database or HTTP calls) are children of it. This also holds inside a stream's iterator.
- A stream span stays open until the stream is enumerated to the end, broken out of, faulted or canceled. **A stream that is never enumerated never ends its span.**

## Metrics

| Instrument | Meter | Tags |
|---|---|---|
| `vitreous.dispatch.duration` (histogram, `s`) | `Vitreous` | `vitreous.message.kind`, `vitreous.message.type`, `vitreous.dispatch.outcome`, `error.type` |
| `vitreous.cache.requests` (counter) | `Vitreous.Caching` | `vitreous.cache.result` (`hit`, `miss`, or `coalesced` when stampede protection shared another caller's handler run), `vitreous.message.type` |
| `vitreous.cache.invalidations` (counter) | `Vitreous.Caching` | `vitreous.cache.invalidation.kind` (`key` or `tag`), `vitreous.message.type` |
| `vitreous.agent_tool.calls` (counter) | `Vitreous` | `gen_ai.tool.name`, `vitreous.agent.outcome` (see [Agent tools](/Vitreous/guides/agent-tools/#tracing)) |

The [Developer UI](/Vitreous/guides/developer-ui/) and OpenTelemetry are independent: either works without the other, and both can run together.

To see the spans and metrics without setting anything up, create a project with the templates' `--aspire` option, e.g. `dotnet new vitreous-api -n Shop --aspire`, and run `dotnet run --project src/Shop.AppHost`. Its ServiceDefaults project subscribes to the `Vitreous` source and meters and exports them to the Aspire dashboard. See [Project templates](/Vitreous/guides/templates/#aspire).
