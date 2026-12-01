using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Vitreous.Abstractions;
using VitreousClean._1.Application.Orders;
using VitreousClean._1.Grpc.Common;
using VitreousClean._1.Grpc.Protos;

namespace VitreousClean._1.Grpc.Services;

/// <summary>
/// Implements the OrderService of <c>Protos/orders.proto</c>. Each call turns a request into a
/// message of the Application layer, and its Result into a reply or an RpcException. A new use case
/// adds an rpc to the .proto and its method here. A call has a DI scope of its own, like an HTTP
/// request, so the handlers get a DbContext of their own too.
/// </summary>
public sealed class OrderGrpcService(ISender sender) : OrderService.OrderServiceBase
{
    public override async Task<PlaceOrderReply> PlaceOrder(PlaceOrderRequest request, ServerCallContext context)
    {
        // Field names follow the command's properties, so a malformed amount is reported on the same
        // field (Lines[0].UnitPrice) as the validator's failures.
        var lines = request.Lines
            .Select(static (l, i) => new PlaceOrderLine(l.Product, l.Quantity, RpcInput.ParseAmount(l.UnitPrice, $"Lines[{i}].UnitPrice")))
            .ToList();

        var placed = await sender.Send(new PlaceOrderCommand(request.CustomerEmail, request.Currency, lines), context.CancellationToken);
        return placed.IsSuccess ? new PlaceOrderReply { Id = placed.Value.ToString() } : throw placed.Error.ToRpcException();
    }

    public override async Task<Order> GetOrder(GetOrderRequest request, ServerCallContext context)
    {
        var order = await sender.Send(new GetOrderQuery(RpcInput.ParseId(request.Id)), context.CancellationToken);
        return order.IsSuccess ? ToMessage(order.Value) : throw order.Error.ToRpcException();
    }

    public override async Task<Empty> ShipOrder(ShipOrderRequest request, ServerCallContext context)
    {
        // An order ships only once: the second time, the domain returns Error.Conflict (FailedPrecondition).
        var shipped = await sender.Send(new ShipOrderCommand(RpcInput.ParseId(request.Id)), context.CancellationToken);
        return shipped.IsSuccess ? new Empty() : throw shipped.Error.ToRpcException();
    }

    // A stream query maps to a server-streaming call: each order is written as soon as EF Core reads it.
    public override async Task ListOrders(ListOrdersRequest request, IServerStreamWriter<Order> responseStream, ServerCallContext context)
    {
        var stream = await sender.CreateStream(new ListOrdersQuery(RpcInput.ParseStatus(request.Status)), context.CancellationToken);
        if (stream.IsFailure)
            throw stream.Error.ToRpcException();

        await foreach (var order in stream.Value.WithCancellation(context.CancellationToken))
            await responseStream.WriteAsync(ToMessage(order), context.CancellationToken);
    }

    private static Order ToMessage(OrderDto order) => new()
    {
        Id            = order.Id.ToString(),
        CustomerEmail = order.CustomerEmail,
        Status        = order.Status,
        Total         = RpcInput.FormatAmount(order.Total),
        Currency      = order.Currency,
        PlacedAt      = Timestamp.FromDateTimeOffset(order.PlacedAt),
        ShippedAt     = order.ShippedAt is { } shippedAt ? Timestamp.FromDateTimeOffset(shippedAt) : null,
        Lines         = { order.Lines.Select(static l => new OrderLine { Product = l.Product, Quantity = l.Quantity, UnitPrice = RpcInput.FormatAmount(l.UnitPrice) }) },
    };
}
