using System.Text.Json.Serialization;
using Vitreous.Abstractions;
using Vitreous.Agents;

namespace Vitreous.Sample.Agents;

public enum OrderStatus { Open, Cancelled }

public sealed record OrderDto(string Number, OrderStatus Status, decimal Total);

/// <summary>Gets an order by its number, with its status and total.</summary>
/// <param name="Number">The order number, like SO-1001.</param>
[AgentTool]
public sealed record GetOrderQuery(string Number) : IQuery<OrderDto>;

/// <summary>Cancels an open order. The customer is refunded in full.</summary>
/// <param name="Number">The order number, like SO-1001.</param>
/// <param name="Reason">Why the order is cancelled, in a few words. Can hold personal details, so the audit masks it.</param>
[AgentTool(Risk = ToolRisk.Write, SupportsDryRun = true)]
public sealed record CancelOrderCommand(string Number, [Sensitive] string Reason) : ICommand<string>;

/// <summary>The sample's orders, in memory.</summary>
public sealed class OrderBook
{
    private readonly Dictionary<string, OrderDto> _orders = new()
    {
        ["SO-1001"] = new("SO-1001", OrderStatus.Open, 42.50m),
    };

    public OrderDto? Find(string number) => _orders.GetValueOrDefault(number);

    public void Cancel(string number) => _orders[number] = _orders[number] with { Status = OrderStatus.Cancelled };
}

public sealed class GetOrderHandler(OrderBook orders) : IQueryHandler<GetOrderQuery, OrderDto>
{
    public ValueTask<Result<OrderDto>> Handle(GetOrderQuery query, CancellationToken ct = default) =>
        ValueTask.FromResult<Result<OrderDto>>(orders.Find(query.Number) is { } order
            ? order
            : Error.NotFound($"Order {query.Number} does not exist."));
}

public sealed class CancelOrderHandler(OrderBook orders) : ICommandHandler<CancelOrderCommand, string>
{
    public ValueTask<Result<string>> Handle(CancelOrderCommand command, CancellationToken ct = default)
    {
        if (orders.Find(command.Number) is not { Status: OrderStatus.Open } order)
            return ValueTask.FromResult<Result<string>>(Error.Conflict($"Order {command.Number} is not open."));

        // A preview (IVitreousAgentTools.PreviewAsync) says what the call would do, and does nothing.
        if (AgentToolCall.Current is { IsDryRun: true })
            return ValueTask.FromResult<Result<string>>($"Would cancel {order.Number} and refund {order.Total:0.00}.");

        orders.Cancel(command.Number);
        return ValueTask.FromResult<Result<string>>($"Cancelled {order.Number} and refunded {order.Total:0.00}.");
    }
}

/// <summary>Writes every tool call to the console. A real app would store them, for example in a database.</summary>
public sealed class ConsoleAuditSink : IAgentToolAuditSink
{
    public ValueTask WriteAsync(AgentToolAuditEntry entry, CancellationToken cancellationToken)
    {
        Console.WriteLine($"  audit: {entry.Tool.Name}{(entry.IsDryRun ? " (dry run)" : "")} {entry.Outcome} {entry.Arguments.GetRawText()}");
        return default;
    }
}

// Native AOT has no reflection-based JSON: every tool's request and result type is listed here.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(GetOrderQuery))]
[JsonSerializable(typeof(OrderDto))]
[JsonSerializable(typeof(CancelOrderCommand))]
[JsonSerializable(typeof(string))]
internal sealed partial class SampleJsonContext : JsonSerializerContext;
