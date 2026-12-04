#if (UseValidation)
using FluentValidation;
#endif
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Razor;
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
using VitreousMvc._1.Common;
using VitreousMvc._1.Features.Todos;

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

// Views live next to their controller, in its feature folder: Features/Todos/Index.cshtml.
builder.Services.Configure<RazorViewEngineOptions>(static o =>
{
    o.ViewLocationFormats.Clear();
    o.ViewLocationFormats.Add("/Features/{1}/{0}" + RazorViewEngine.ViewExtension);
    o.ViewLocationFormats.Add("/Features/Shared/{0}" + RazorViewEngine.ViewExtension);
});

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
#if (UseDevUI)

// Live traces of every dispatch at /vitreous. Off outside Development unless you enable it.
builder.Services.AddVitreousDevUI();
#endif

builder.Services.AddSingleton<TodoStore>();

var app = builder.Build();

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
    pattern: "{controller=Todos}/{action=Index}/{id?}");
#else
// Serves wwwroot with compression and fingerprinted, cacheable URLs.
app.MapStaticAssets();
app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Todos}/{action=Index}/{id?}")
    .WithStaticAssets();
#endif

#if (UseAspire)
// /health and /alive, in Development only. The AppHost waits for /health before it shows the app as running.
app.MapDefaultEndpoints();

#endif
app.Run();

// Lets the tests start the app with WebApplicationFactory<Program>.
public partial class Program;
