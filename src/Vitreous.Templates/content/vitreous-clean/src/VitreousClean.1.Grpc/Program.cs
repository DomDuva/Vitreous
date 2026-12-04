using Vitreous;
using VitreousClean._1.Application;
using VitreousClean._1.Grpc.Services;
using VitreousClean._1.Infrastructure;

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

// Generated at build time by Vitreous.SourceGeneration: registers the handlers of every layer and
// a dispatcher that calls them without reflection. Handlers are scoped, like a DbContext.
builder.Services.AddVitreousHandlers();

// Application first: its behaviors (logging, validation) run outside Infrastructure's (caching).
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Development only: in production, apply the migrations before the app starts (see the README),
// because several instances starting at once would each try to migrate.
if (app.Environment.IsDevelopment())
    await app.Services.MigrateDatabaseAsync();

app.MapGrpcService<OrderGrpcService>();

if (app.Environment.IsDevelopment())
    app.MapGrpcReflectionService();

app.MapGet("/", () => "This is a gRPC service: call it with a gRPC client, such as grpcurl or Postman.");

#if (UseAspire)
// /health and /alive, in Development only. The AppHost waits for /health before it shows the app as running.
app.MapDefaultEndpoints();

#endif
await app.RunAsync();

// Lets the tests start the app with WebApplicationFactory<Program>.
public partial class Program;
