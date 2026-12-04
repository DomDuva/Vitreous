using System.Text.Json.Serialization;

namespace Vitreous.AgentsTests;

public enum OrderStatus { Open, Shipped }

public sealed record OrderDto(string Number, OrderStatus Status, decimal Total);

/// <summary>Gets an order by its number.</summary>
/// <param name="OrderNumber">The order number, like SO-1001.</param>
/// <param name="IncludeLines">Whether to include the order lines.</param>
[AgentTool(Tags = ["orders"])]
public sealed record GetOrderQuery(string OrderNumber, bool IncludeLines = false) : IQuery<OrderDto>;

/// <summary>A postal address.</summary>
/// <param name="Street">Street and house number.</param>
/// <param name="Country">Two-letter ISO country code.</param>
public sealed record Address(string Street, string Country);

public sealed record ShipmentDto(string OrderNumber, string TrackingCode);

/// <summary>Ships an order to an address.</summary>
/// <param name="OrderNumber">The order to ship.</param>
/// <param name="Destination">Where to ship it.</param>
/// <param name="Note">An optional note for the courier.</param>
/// <param name="Speed">How fast to ship.</param>
[AgentTool(Tags = ["orders", "shipping"])]
public sealed record ShipOrderCommand(string OrderNumber, Address Destination, string? Note, ShippingSpeed Speed = ShippingSpeed.Standard)
    : ICommand<ShipmentDto>;

[JsonConverter(typeof(JsonStringEnumConverter<ShippingSpeed>))]
public enum ShippingSpeed { Standard, Express }

[AgentTool("delete_order", Risk = ToolRisk.Destructive, Description = "Deletes an order permanently.")]
public sealed record DeleteOrder(string OrderNumber) : ICommand;

/// <summary>Fails with an exception.</summary>
[AgentTool]
public sealed record ExplodeQuery([property: Sensitive] string Secret) : IQuery<int>;

/// <summary>Reports the ambient agent tool call.</summary>
[AgentTool(Risk = ToolRisk.Read)]
public sealed record WhoAmICommand : ICommand<CallInfo>;

public sealed record CallInfo(string? Tool, string? CallId, string? RunId, Guid ScopeId);

/// <summary>Never finishes until cancelled.</summary>
[AgentTool]
public sealed record WaitForeverQuery : IQuery<int>;

// Not a tool: no [AgentTool].
public sealed record PlainQuery : IQuery<int>;

public sealed class ScopedMarker
{
    public Guid Id { get; } = Guid.NewGuid();
}

/// <summary>Records what the handlers did.</summary>
public sealed class OrderStore
{
    private readonly List<string> _calls = [];

    public IReadOnlyList<string> Calls
    {
        get { lock (_calls) return _calls.ToArray(); }
    }

    public void Record(string call)
    {
        lock (_calls) _calls.Add(call);
    }
}

public sealed class GetOrderHandler(OrderStore store) : IQueryHandler<GetOrderQuery, OrderDto>
{
    public ValueTask<Result<OrderDto>> Handle(GetOrderQuery query, CancellationToken ct = default)
    {
        store.Record("get " + query.OrderNumber);
        return ValueTask.FromResult<Result<OrderDto>>(query.OrderNumber == "SO-1001"
            ? new OrderDto("SO-1001", OrderStatus.Open, 42.5m)
            : Error.NotFound($"Order {query.OrderNumber} does not exist."));
    }
}

public sealed class ShipOrderHandler(OrderStore store) : ICommandHandler<ShipOrderCommand, ShipmentDto>
{
    public ValueTask<Result<ShipmentDto>> Handle(ShipOrderCommand command, CancellationToken ct = default)
    {
        if (command.Destination.Country.Length != 2)
        {
            return ValueTask.FromResult<Result<ShipmentDto>>(Error.Validation(
                "The destination is not valid.",
                new Dictionary<string, string[]> { ["destination.country"] = ["Use a two-letter ISO country code."] }));
        }

        store.Record($"ship {command.OrderNumber} to {command.Destination.Country} ({command.Speed})");
        return ValueTask.FromResult<Result<ShipmentDto>>(new ShipmentDto(command.OrderNumber, "TRK-1"));
    }
}

public sealed class DeleteOrderHandler(OrderStore store) : ICommandHandler<DeleteOrder>
{
    public ValueTask<Result> Handle(DeleteOrder command, CancellationToken ct = default)
    {
        store.Record("delete " + command.OrderNumber);
        return ValueTask.FromResult(Result.Success);
    }
}

public sealed class ExplodeHandler : IQueryHandler<ExplodeQuery, int>
{
    public ValueTask<Result<int>> Handle(ExplodeQuery query, CancellationToken ct = default) =>
        throw new InvalidOperationException("Connection string Server=db;Password=internal-db-pw failed.");
}

public sealed class WhoAmIHandler(ScopedMarker marker) : ICommandHandler<WhoAmICommand, CallInfo>
{
    public ValueTask<Result<CallInfo>> Handle(WhoAmICommand command, CancellationToken ct = default)
    {
        var call = AgentToolCall.Current;
        var runId = call is not null && call.Items.TryGetValue("runId", out var id) ? id as string : null;
        return ValueTask.FromResult<Result<CallInfo>>(new CallInfo(call?.Tool.Name, call?.CallId, runId, marker.Id));
    }
}

public sealed class WaitForeverHandler : IQueryHandler<WaitForeverQuery, int>
{
    public async ValueTask<Result<int>> Handle(WaitForeverQuery query, CancellationToken ct = default)
    {
        await Task.Delay(Timeout.Infinite, ct);
        return 0;
    }
}

public sealed class PlainHandler : IQueryHandler<PlainQuery, int>
{
    public ValueTask<Result<int>> Handle(PlainQuery query, CancellationToken ct = default) => ValueTask.FromResult<Result<int>>(1);
}
