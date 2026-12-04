using Vitreous;
#if (UseDevUI)
using Vitreous.DevUI.Extensions;
#endif
using VitreousClean._1.Application;
using VitreousClean._1.Blazor.Common;
using VitreousClean._1.Blazor.Components;
using VitreousClean._1.Infrastructure;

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

// Generated at build time by Vitreous.SourceGeneration: registers the handlers of every layer and
// a dispatcher that calls them without reflection. Handlers are scoped, like a DbContext.
builder.Services.AddVitreousHandlers();

// What components send through: a scope of its own for every message, so every message gets its
// own DbContext (see ScopedSender).
builder.Services.AddSingleton<ScopedSender>();

// Application first: its behaviors (logging, validation) run outside Infrastructure's (caching).
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
#if (UseDevUI)

// Live traces of every dispatch at /vitreous. Off outside Development unless you enable it.
builder.Services.AddVitreousDevUI();
#endif

var app = builder.Build();

// Development only: in production, apply the migrations before the app starts (see the README),
// because several instances starting at once would each try to migrate.
if (app.Environment.IsDevelopment())
    await app.Services.MigrateDatabaseAsync();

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
await app.RunAsync();

// Lets the tests start the app with WebApplicationFactory<Program>.
public partial class Program;
