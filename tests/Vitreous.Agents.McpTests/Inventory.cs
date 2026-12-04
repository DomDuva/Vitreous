namespace Vitreous.Agents.McpTests;

/// <summary>Gets how many of a product are in stock.</summary>
/// <param name="Sku">The product's stock keeping unit.</param>
[AgentTool]
public sealed record GetStockQuery(string Sku) : IQuery<int>;

/// <summary>Orders more of a product from the supplier.</summary>
/// <param name="Sku">The product's stock keeping unit.</param>
/// <param name="Quantity">How many to order.</param>
/// <param name="SupplierPin">The supplier account PIN.</param>
[AgentTool(SupportsDryRun = true)]
public sealed record RestockCommand(string Sku, int Quantity, [Sensitive] string SupplierPin) : ICommand<string>;

/// <summary>Removes a product and its history.</summary>
/// <param name="Sku">The product's stock keeping unit.</param>
[AgentTool(Risk = ToolRisk.Destructive)]
public sealed record PurgeProductCommand(string Sku) : ICommand;

public sealed class Warehouse
{
    private readonly List<string> _calls = [];

    public IReadOnlyList<string> Calls { get { lock (_calls) return _calls.ToArray(); } }

    public void Record(string call) { lock (_calls) _calls.Add(call); }
}

public sealed class GetStockHandler(Warehouse warehouse) : IQueryHandler<GetStockQuery, int>
{
    public ValueTask<Result<int>> Handle(GetStockQuery query, CancellationToken ct = default)
    {
        warehouse.Record("stock " + query.Sku);
        return ValueTask.FromResult<Result<int>>(query.Sku == "SKU-1" ? 12 : Error.NotFound($"No product {query.Sku}."));
    }
}

public sealed class RestockHandler(Warehouse warehouse) : ICommandHandler<RestockCommand, string>
{
    public ValueTask<Result<string>> Handle(RestockCommand command, CancellationToken ct = default)
    {
        if (AgentToolCall.Current is { IsDryRun: true })
            return ValueTask.FromResult<Result<string>>($"Would order {command.Quantity} of {command.Sku}.");

        warehouse.Record($"restock {command.Sku} {command.Quantity}");
        return ValueTask.FromResult<Result<string>>($"Ordered {command.Quantity} of {command.Sku}.");
    }
}

public sealed class PurgeProductHandler(Warehouse warehouse) : ICommandHandler<PurgeProductCommand>
{
    public ValueTask<Result> Handle(PurgeProductCommand command, CancellationToken ct = default)
    {
        warehouse.Record("purge " + command.Sku);
        return ValueTask.FromResult(Result.Success);
    }
}
