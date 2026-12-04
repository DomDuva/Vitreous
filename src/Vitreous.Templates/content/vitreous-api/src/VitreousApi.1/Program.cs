#if (aot)
using System.Text.Json;
#endif
#if (UseValidation)
using FluentValidation;
#endif
#if (UseEfCore)
using Microsoft.EntityFrameworkCore;
#endif
#if (UseOpenApi)
using Scalar.AspNetCore;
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
using VitreousApi._1.Common;
#if (UseEfCore)
using VitreousApi._1.Data;
#endif
using VitreousApi._1.Features.Todos;

#if (aot)
var builder = WebApplication.CreateSlimBuilder(args);

// Native AOT has no reflection-based JSON: every type that crosses the wire is listed in
// AppJsonContext, and the System.Text.Json source generator writes its serializer.
builder.Services.ConfigureHttpJsonOptions(static o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonContext.Default));
#else
var builder = WebApplication.CreateBuilder(args);
#endif
#if (UseAspire)

// The Aspire service defaults (ServiceDefaults project): OpenTelemetry, exported to the dashboard
// when the AppHost runs the app, health checks, service discovery and resilient HttpClients.
builder.AddServiceDefaults();
#endif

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
#if (aot)
builder.Services.AddVitreousCaching(static o =>
    o.JsonSerializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = AppJsonContext.Default });
#else
builder.Services.AddVitreousCaching();
#endif
#elif (caching == "redis")

// Caches the result of every ICacheableQuery in Redis (compose.yaml runs one locally). If Redis is
// down, queries still run: cache errors count as misses.
builder.Services.AddVitreousRedisCaching(o =>
{
    o.ConnectionString = builder.Configuration.GetConnectionString("Redis");
#if (aot)
    o.JsonSerializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = AppJsonContext.Default };
#endif
});
#endif
#if (UseDevUI)

// Live traces of every dispatch at /vitreous. Off outside Development unless you enable it.
builder.Services.AddVitreousDevUI();
#endif

#if (UseEfCore)
// Scoped, like the handlers: each request gets its own context.
#if (DbSqlite)
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(builder.Configuration.DatabaseConnectionString()));
#elif (DbPostgres)
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(builder.Configuration.DatabaseConnectionString()));
#elif (DbSqlServer)
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(builder.Configuration.DatabaseConnectionString()));
#elif (DbMySql)
builder.Services.AddDbContext<AppDbContext>(o => o.UseMySQL(builder.Configuration.DatabaseConnectionString()));
#endif
#else
builder.Services.AddSingleton<TodoStore>();
#endif
#if (UseOpenApi)

#if (Net8)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
#else
builder.Services.AddOpenApi();
#endif
#endif

var app = builder.Build();

#if (UseEfCore)
// Development only: in production, apply the migrations before the app starts (see the README),
// because several instances starting at once would each try to migrate.
if (app.Environment.IsDevelopment())
    await app.Services.MigrateDatabaseAsync();

#endif
#if (UseOpenApi || UseDevUI)
if (app.Environment.IsDevelopment())
{
#if (UseOpenApi)
#if (Net8)
    app.UseSwagger(static o => o.RouteTemplate = "openapi/{documentName}.json");
#else
    app.MapOpenApi();                 // /openapi/v1.json
#endif
    app.MapScalarApiReference();      // /scalar/v1
#endif
#if (UseDevUI)
    app.MapVitreousDevUI();           // /vitreous
#endif
}

#endif
app.MapTodos();

#if (UseAspire)
// /health and /alive, in Development only. The AppHost waits for /health before it shows the app as running.
app.MapDefaultEndpoints();

#endif
app.Run();

// Lets the tests start the app with WebApplicationFactory<Program>.
public partial class Program;
