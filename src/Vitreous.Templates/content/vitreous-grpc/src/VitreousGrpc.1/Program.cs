#if (UseValidation)
using FluentValidation;
#endif
using Vitreous;
#if (caching == "memory")
using Vitreous.Caching;
#elif (caching == "redis")
using Vitreous.Caching.Redis;
#endif
#if (UseValidation)
using Vitreous.FluentValidation;
#endif
using VitreousGrpc._1.Common;
using VitreousGrpc._1.Features.Todos;

var builder = WebApplication.CreateBuilder(args);
#if (UseAspire)

// The Aspire service defaults (ServiceDefaults project): OpenTelemetry, exported to the dashboard
// when the AppHost runs the app, health checks, service discovery and resilient HttpClients.
builder.AddServiceDefaults();
#endif

// gRPC runs over HTTP/2. appsettings.json makes Kestrel speak only HTTP/2, which it then accepts
// without TLS, as gRPC clients do in development.
builder.Services.AddGrpc();

// Lets tools such as grpcurl and Postman list the services and call them without the .proto.
// It is mapped in Development only (below): it describes the whole API to anyone who asks.
builder.Services.AddGrpcReflection();

// Generated at build time by Vitreous.SourceGeneration: registers every handler in this project
// and a dispatcher that calls them without reflection. Handlers are scoped, like a DbContext.
builder.Services.AddVitreousHandlers();

// Pipeline behaviors wrap every command and query. They run in registration order, outermost first.
builder.Services.AddVitreousBehavior(typeof(LoggingBehavior<,>));
#if (UseValidation)

// Runs each message's validators before its handler. Invalid messages return Error.Validation.
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddVitreousValidation();
#endif
#if (caching == "memory")

// Caches the result of every ICacheableQuery. The in-memory IDistributedCache suits one instance;
// switch to Vitreous.Caching.Redis when you run several.
builder.Services.AddDistributedMemoryCache();
builder.Services.AddVitreousCaching();
#elif (caching == "redis")

// Caches the result of every ICacheableQuery in Redis (compose.yaml runs one locally). If Redis is
// down, queries still run: cache errors count as misses.
builder.Services.AddVitreousRedisCaching(o => o.ConnectionString = builder.Configuration.GetConnectionString("Redis"));
#endif

builder.Services.AddSingleton<TodoStore>();

var app = builder.Build();

app.MapGrpcService<TodoGrpcService>();

if (app.Environment.IsDevelopment())
    app.MapGrpcReflectionService();

app.MapGet("/", () => "This is a gRPC service: call it with a gRPC client, such as grpcurl or Postman.");

#if (UseAspire)
// /health and /alive, in Development only. The AppHost waits for /health before it shows the app as running.
app.MapDefaultEndpoints();

#endif
app.Run();

// Lets the tests start the app with WebApplicationFactory<Program>.
public partial class Program;
