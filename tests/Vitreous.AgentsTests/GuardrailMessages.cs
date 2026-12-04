using Vitreous.Caching.Abstractions;

namespace Vitreous.AgentsTests;

// Messages for the audit, budget and dry-run tests.

/// <summary>Gets the price of a product.</summary>
/// <param name="Sku">The product's stock keeping unit.</param>
[AgentTool]
public sealed record GetPriceQuery(string Sku) : ICacheableQuery<decimal>
{
    public string CacheKey => "price:" + Sku;

    public TimeSpan? AbsoluteExpiration => TimeSpan.FromMinutes(5);

    public TimeSpan? SlidingExpiration => null;
}

/// <summary>Quotes a price for a quantity of a product.</summary>
/// <param name="Sku">The product's stock keeping unit.</param>
/// <param name="Quantity">How many.</param>
[AgentTool]
public sealed record GetQuoteQuery(string Sku, int Quantity) : IQuery<decimal>;

/// <summary>Database credentials.</summary>
/// <param name="User">The user name.</param>
/// <param name="Password">The password.</param>
public sealed record DbCredentials(string User, [Sensitive] string Password);

/// <summary>Connects to a database.</summary>
/// <param name="Host">The database host.</param>
/// <param name="ApiKey">The key of the database API.</param>
/// <param name="Credentials">The primary's credentials.</param>
/// <param name="Replicas">The replicas' credentials.</param>
[AgentTool(Risk = ToolRisk.Read)]
public sealed record ConnectDatabaseCommand(
    string Host,
    [Sensitive] string ApiKey,
    DbCredentials Credentials,
    IReadOnlyList<DbCredentials>? Replicas = null) : ICommand<string>;

/// <summary>Scales a deployment to a number of replicas.</summary>
/// <param name="Name">The deployment.</param>
/// <param name="Replicas">The number of replicas.</param>
[AgentTool(SupportsDryRun = true)]
public sealed record ScaleDeploymentCommand(string Name, int Replicas) : ICommand<string>;

public sealed class GetPriceHandler(OrderStore store) : IQueryHandler<GetPriceQuery, decimal>
{
    public ValueTask<Result<decimal>> Handle(GetPriceQuery query, CancellationToken ct = default)
    {
        store.Record("price " + query.Sku);
        return ValueTask.FromResult<Result<decimal>>(9.5m);
    }
}

public sealed class GetQuoteHandler(ISender sender) : IQueryHandler<GetQuoteQuery, decimal>
{
    public async ValueTask<Result<decimal>> Handle(GetQuoteQuery query, CancellationToken ct = default)
    {
        var price = await sender.Send(new GetPriceQuery(query.Sku), ct);
        return price.IsSuccess ? price.Value * query.Quantity : price.Error;
    }
}

public sealed class ConnectDatabaseHandler(OrderStore store) : ICommandHandler<ConnectDatabaseCommand, string>
{
    public ValueTask<Result<string>> Handle(ConnectDatabaseCommand command, CancellationToken ct = default)
    {
        store.Record("connect " + command.Host);
        return ValueTask.FromResult<Result<string>>("connected");
    }
}

public sealed class ScaleDeploymentHandler(OrderStore store) : ICommandHandler<ScaleDeploymentCommand, string>
{
    public ValueTask<Result<string>> Handle(ScaleDeploymentCommand command, CancellationToken ct = default)
    {
        if (AgentToolCall.Current is { IsDryRun: true })
            return ValueTask.FromResult<Result<string>>($"Would scale {command.Name} to {command.Replicas} replicas.");

        store.Record($"scale {command.Name} to {command.Replicas}");
        return ValueTask.FromResult<Result<string>>($"Scaled {command.Name} to {command.Replicas} replicas.");
    }
}

/// <summary>Records every audit entry.</summary>
public sealed class RecordingAuditSink : IAgentToolAuditSink
{
    private readonly List<AgentToolAuditEntry> _entries = [];

    public IReadOnlyList<AgentToolAuditEntry> Entries
    {
        get { lock (_entries) return _entries.ToArray(); }
    }

    public ValueTask WriteAsync(AgentToolAuditEntry entry, CancellationToken cancellationToken)
    {
        lock (_entries) _entries.Add(entry);
        return default;
    }
}

/// <summary>A clock the budget tests move by hand.</summary>
public sealed class ManualTimeProvider : TimeProvider
{
    private long _ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => Interlocked.Read(ref _ticks);

    public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero).AddTicks(GetTimestamp());

    public void Advance(TimeSpan by) => Interlocked.Add(ref _ticks, by.Ticks);
}
