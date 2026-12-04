// The AppHost describes what runs on your machine in development. dotnet run starts each resource,
// waits until the ones the app needs are healthy, then starts the app with their connection strings.
var builder = DistributedApplication.CreateBuilder(args);
#if (DbPostgres)

// A PostgreSQL container with a new database. The app gets its connection string as
// ConnectionStrings:Database, the name AddInfrastructure reads. The container and its data go away
// when the AppHost stops: add .WithDataVolume() to AddPostgres to keep them.
var database = builder.AddPostgres("postgres").AddDatabase("database", databaseName: "DATABASE_NAME");
#elif (DbSqlServer)

// A SQL Server container with a new database. The app gets its connection string as
// ConnectionStrings:Database, the name AddInfrastructure reads. The container and its data go away
// when the AppHost stops: add .WithDataVolume() to AddSqlServer to keep them.
var database = builder.AddSqlServer("sqlserver").AddDatabase("database", databaseName: "DATABASE_NAME");
#elif (DbMySql)

// A MySQL container with a new database. The app gets its connection string as
// ConnectionStrings:Database, the name AddInfrastructure reads. The container and its data go away
// when the AppHost stops: add .WithDataVolume() to AddMySql to keep them.
var database = builder.AddMySql("mysql").AddDatabase("database", databaseName: "DATABASE_NAME");
#endif
#if (caching == "redis")

// The cache. The app gets its connection string as ConnectionStrings:Redis.
var redis = builder.AddRedis("redis");
#endif

#if (Aspire17)
var app = builder.AddDotnetProject("APP_RESOURCE", "../APP_PROJECT/APP_PROJECT.csproj");
#else
var app = builder.AddProject("APP_RESOURCE", "../APP_PROJECT/APP_PROJECT.csproj");
#endif
#if (ServerDatabase)
app.WithReference(database, connectionName: "Database").WaitFor(database);
#endif
#if (caching == "redis")
app.WithReference(redis, connectionName: "Redis").WaitFor(redis);
#endif
#if (!UseHost && !UseGrpc)

// The dashboard shows the app as healthy once /health answers (MapDefaultEndpoints, Development only).
app.WithHttpHealthCheck("/health");
#endif

builder.Build().Run();
