#if (UseValidation)
using FluentValidation;
#endif
using Vitreous;
#if (caching == "memory")
using Vitreous.Caching;
#elif (caching == "redis")
using Vitreous.Caching.Redis;
#endif
#if (UseDevUI)
using Vitreous.DevUI.Extensions;
#endif
#if (UseValidation)
using Vitreous.FluentValidation;
#endif
using VitreousBlazor._1.Common;
using VitreousBlazor._1.Components;
using VitreousBlazor._1.Features.Todos;

var builder = WebApplication.CreateBuilder(args);
#if (UseAspire)

// The Aspire service defaults (ServiceDefaults project): OpenTelemetry, exported to the dashboard
// when the AppHost runs the app, health checks, service discovery and resilient HttpClients.
builder.AddServiceDefaults();
#endif

// Components are rendered on the server. A page with @rendermode InteractiveServer then stays
// connected to it over a WebSocket (the circuit) and handles clicks and form submits there.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Generated at build time by Vitreous.SourceGeneration: registers every handler in this project
// and a dispatcher that calls them without reflection. Handlers are scoped, like a DbContext.
builder.Services.AddVitreousHandlers();

// What components send through: a scope of its own for every message (see ScopedSender).
builder.Services.AddSingleton<ScopedSender>();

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
#if (UseDevUI)

// Live traces of every dispatch at /vitreous. Off outside Development unless you enable it.
builder.Services.AddVitreousDevUI();
#endif

builder.Services.AddSingleton<TodoStore>();

var app = builder.Build();

// In Development, an exception shows the developer exception page instead.
if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/error", createScopeForErrors: true);

// A 404 or another status code without a page shows the error page (Components/Pages/Error.razor).
#if (Framework == "net8.0" || Framework == "net9.0")
app.UseStatusCodePagesWithReExecute("/error/{0}");
#else
// The error page gets a DI scope of its own: the page that failed may have used the request's.
app.UseStatusCodePagesWithReExecute("/error/{0}", createScopeForStatusCodePages: true);
#endif
#if (Net8)
app.UseStaticFiles();
#endif

// Form posts to a page need the antiforgery token that EditForm writes.
app.UseAntiforgery();
#if (UseDevUI)

if (app.Environment.IsDevelopment())
    app.MapVitreousDevUI();           // /vitreous
#endif

#if (!Net8)
// Serves wwwroot with compression and fingerprinted, cacheable URLs.
app.MapStaticAssets();
#endif
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

#if (UseAspire)
// /health and /alive, in Development only. The AppHost waits for /health before it shows the app as running.
app.MapDefaultEndpoints();

#endif
app.Run();

// Lets the tests start the app with WebApplicationFactory<Program>.
public partial class Program;
