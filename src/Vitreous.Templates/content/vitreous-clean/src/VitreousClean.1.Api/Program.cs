using Scalar.AspNetCore;
using Vitreous;
#if (UseDevUI)
using Vitreous.DevUI.Extensions;
#endif
using VitreousClean._1.Api.Orders;
using VitreousClean._1.Application;
using VitreousClean._1.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
#if (UseAspire)

// The Aspire service defaults (ServiceDefaults project): OpenTelemetry, exported to the dashboard
// when the AppHost runs the app, health checks, service discovery and resilient HttpClients.
builder.AddServiceDefaults();
#endif

// Generated at build time by Vitreous.SourceGeneration: registers the handlers of every layer and
// a dispatcher that calls them without reflection. Handlers are scoped, like a DbContext.
builder.Services.AddVitreousHandlers();

// Application first: its behaviors (logging, validation) run outside Infrastructure's (caching).
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
#if (UseDevUI)

// Live traces of every dispatch at /vitreous. Off outside Development unless you enable it.
builder.Services.AddVitreousDevUI();
#endif

#if (Net8)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
#else
builder.Services.AddOpenApi();
#endif

var app = builder.Build();

// Development only: in production, apply the migrations before the app starts (see the README),
// because several instances starting at once would each try to migrate.
if (app.Environment.IsDevelopment())
    await app.Services.MigrateDatabaseAsync();

if (app.Environment.IsDevelopment())
{
#if (Net8)
    app.UseSwagger(static o => o.RouteTemplate = "openapi/{documentName}.json");
#else
    app.MapOpenApi();                 // /openapi/v1.json
#endif
    app.MapScalarApiReference();      // /scalar/v1
#if (UseDevUI)
    app.MapVitreousDevUI();           // /vitreous
#endif
}

app.MapOrders();

#if (UseAspire)
// /health and /alive, in Development only. The AppHost waits for /health before it shows the app as running.
app.MapDefaultEndpoints();

#endif
await app.RunAsync();

// Lets the tests start the app with WebApplicationFactory<Program>.
public partial class Program;
