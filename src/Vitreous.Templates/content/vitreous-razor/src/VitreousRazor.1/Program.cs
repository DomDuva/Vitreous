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
using VitreousRazor._1.Common;
using VitreousRazor._1.Features.Todos;

var builder = WebApplication.CreateBuilder(args);
#if (UseAspire)

// The Aspire service defaults (ServiceDefaults project): OpenTelemetry, exported to the dashboard
// when the AppHost runs the app, health checks, service discovery and resilient HttpClients.
builder.AddServiceDefaults();
#endif

// Pages live in their feature folder, next to the messages and handlers they send:
// Features/Todos/Create.cshtml answers /Todos/Create. Razor Pages check the antiforgery token of
// every form post, so another site can't post a form on a signed-in user's behalf.
builder.Services.AddRazorPages(static o =>
{
    o.RootDirectory = "/Features";
    o.Conventions.AddPageRoute("/Todos/Index", "");
})
.AddMvcOptions(static o =>
    // Vitreous validates the messages. Without this, Razor Pages would also treat every
    // non-nullable string as required, and report an empty field twice.
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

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

// A 404 or another status code without a page shows the error page (Features/Errors).
app.UseStatusCodePagesWithReExecute("/error/{0}");
#if (Net8)
app.UseStaticFiles();
#endif
#if (UseDevUI)

if (app.Environment.IsDevelopment())
    app.MapVitreousDevUI();           // /vitreous
#endif

#if (Net8)
app.MapRazorPages();
#else
// Serves wwwroot with compression and fingerprinted, cacheable URLs.
app.MapStaticAssets();
app.MapRazorPages()
    .WithStaticAssets();
#endif

#if (UseAspire)
// /health and /alive, in Development only. The AppHost waits for /health before it shows the app as running.
app.MapDefaultEndpoints();

#endif
app.Run();

// Lets the tests start the app with WebApplicationFactory<Program>.
public partial class Program;
