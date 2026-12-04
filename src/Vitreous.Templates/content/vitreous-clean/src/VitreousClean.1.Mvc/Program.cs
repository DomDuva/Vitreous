using Microsoft.AspNetCore.Mvc;
using Vitreous;
#if (UseDevUI)
using Vitreous.DevUI.Extensions;
#endif
using VitreousClean._1.Application;
using VitreousClean._1.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
#if (UseAspire)

// The Aspire service defaults (ServiceDefaults project): OpenTelemetry, exported to the dashboard
// when the AppHost runs the app, health checks, service discovery and resilient HttpClients.
builder.AddServiceDefaults();
#endif

builder.Services.AddControllersWithViews(static o =>
{
    // Every form post must carry the antiforgery token that the form tag helper writes, so another
    // site can't post a form on a signed-in user's behalf.
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());

    // Vitreous validates the messages. Without this, MVC would also treat every non-nullable string
    // as required, and report an empty field twice.
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});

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

var app = builder.Build();

// Development only: in production, apply the migrations before the app starts (see the README),
// because several instances starting at once would each try to migrate.
if (app.Environment.IsDevelopment())
    await app.Services.MigrateDatabaseAsync();

// In Development, an exception shows the developer exception page instead.
if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/error");

// A 404 or another status code without a page shows the error page (ErrorController).
app.UseStatusCodePagesWithReExecute("/error/{0}");
#if (Net8)
app.UseStaticFiles();
#endif
#if (UseDevUI)

if (app.Environment.IsDevelopment())
    app.MapVitreousDevUI();           // /vitreous
#endif

#if (Net8)
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Orders}/{action=Index}/{id?}");
#else
// Serves wwwroot with compression and fingerprinted, cacheable URLs.
app.MapStaticAssets();
app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Orders}/{action=Index}/{id?}")
    .WithStaticAssets();
#endif

#if (UseAspire)
// /health and /alive, in Development only. The AppHost waits for /health before it shows the app as running.
app.MapDefaultEndpoints();

#endif
await app.RunAsync();

// Lets the tests start the app with WebApplicationFactory<Program>.
public partial class Program;
