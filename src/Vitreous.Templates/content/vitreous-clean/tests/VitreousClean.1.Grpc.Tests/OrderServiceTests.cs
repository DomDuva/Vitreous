using System.Globalization;
using Google.Rpc;
using Grpc.Core;
using VitreousClean._1.Grpc.Protos;

namespace VitreousClean._1.Grpc.Tests;

/// <summary>
/// Calls the service the way another app does, through the generated client: the gRPC service,
/// the generated dispatcher, the pipeline behaviors, the handlers and the database.
/// </summary>
public sealed class OrderServiceTests(GrpcFactory factory) : IClassFixture<GrpcFactory>
{
    private readonly OrderService.OrderServiceClient _client = factory.CreateOrderClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_placed_order_can_be_read()
    {
        var placed = await PlaceOrder(quantity: 2, unitPrice: "49.90");

        var order = await _client.GetOrderAsync(new GetOrderRequest { Id = placed.Id }, cancellationToken: Ct);

        Assert.Equal("Placed", order.Status);
        Assert.Equal(99.80m, decimal.Parse(order.Total, CultureInfo.InvariantCulture));
        Assert.Equal("Keyboard", Assert.Single(order.Lines).Product);
    }

    [Fact]
    public async Task An_order_with_invalid_input_is_an_invalid_argument_on_its_fields()
    {
        var call = PlaceOrder(quantity: 0, unitPrice: "49.90");

        var error = await Assert.ThrowsAsync<RpcException>(() => call);
        Assert.Equal(StatusCode.InvalidArgument, error.StatusCode);
#if (UseValidation)
        Assert.Contains(FieldViolations(error), v => v.Field == "Lines[0].Quantity");
#endif
    }

    [Fact]
    public async Task An_order_that_breaks_a_business_rule_is_an_invalid_argument()
    {
        // Passes the validator: that a price has at most two decimals is a rule of the domain.
        var call = PlaceOrder(quantity: 1, unitPrice: "0.001");

        var error = await Assert.ThrowsAsync<RpcException>(() => call);
        Assert.Equal(StatusCode.InvalidArgument, error.StatusCode);
        Assert.Contains(FieldViolations(error), v => v.Field == "Amount" && v.Description.Contains("at most two decimals"));
    }

    [Fact]
    public async Task A_malformed_amount_is_an_invalid_argument_on_its_field()
    {
        var call = PlaceOrder(quantity: 1, unitPrice: "ten");

        var error = await Assert.ThrowsAsync<RpcException>(() => call);
        Assert.Equal(StatusCode.InvalidArgument, error.StatusCode);
        Assert.Contains(FieldViolations(error), v => v.Field == "Lines[0].UnitPrice");
    }

    [Fact]
    public async Task An_unknown_order_is_not_found()
    {
        var call = _client.GetOrderAsync(new GetOrderRequest { Id = Guid.NewGuid().ToString() }, cancellationToken: Ct);

        var error = await Assert.ThrowsAsync<RpcException>(() => call.ResponseAsync);
        Assert.Equal(StatusCode.NotFound, error.StatusCode);
    }

    [Fact]
    public async Task An_order_ships_once()
    {
        var placed = await PlaceOrder(quantity: 1, unitPrice: "10");

        await _client.ShipOrderAsync(new ShipOrderRequest { Id = placed.Id }, cancellationToken: Ct);
        var second = _client.ShipOrderAsync(new ShipOrderRequest { Id = placed.Id }, cancellationToken: Ct);

        var error = await Assert.ThrowsAsync<RpcException>(() => second.ResponseAsync);
        Assert.Equal(StatusCode.FailedPrecondition, error.StatusCode);
        Assert.Equal("Shipped", (await _client.GetOrderAsync(new GetOrderRequest { Id = placed.Id }, cancellationToken: Ct)).Status);
    }

    [Fact]
    public async Task Orders_are_streamed_by_status()
    {
        var placed = await PlaceOrder(quantity: 1, unitPrice: "10");

        using var call = _client.ListOrders(new ListOrdersRequest { Status = "Shipped" }, cancellationToken: Ct);
        var ids = new List<string>();
        await foreach (var order in call.ResponseStream.ReadAllAsync(Ct))
            ids.Add(order.Id);

        Assert.DoesNotContain(placed.Id, ids);
    }

    [Fact]
    public async Task An_unknown_status_is_an_invalid_argument()
    {
        using var call = _client.ListOrders(new ListOrdersRequest { Status = "Lost" }, cancellationToken: Ct);

        var error = await Assert.ThrowsAsync<RpcException>(() => call.ResponseStream.MoveNext(Ct));
        Assert.Equal(StatusCode.InvalidArgument, error.StatusCode);
        Assert.Contains(FieldViolations(error), v => v.Field == "Status");
    }

    private Task<PlaceOrderReply> PlaceOrder(int quantity, string unitPrice) =>
        _client.PlaceOrderAsync(new PlaceOrderRequest
        {
            CustomerEmail = "ada@example.com",
            Currency      = "EUR",
            Lines         = { new OrderLine { Product = "Keyboard", Quantity = quantity, UnitPrice = unitPrice } },
        }, cancellationToken: Ct).ResponseAsync;

    // The failures per field, from the grpc-status-details-bin trailer (the gRPC rich error model).
    private static IEnumerable<BadRequest.Types.FieldViolation> FieldViolations(RpcException error) =>
        error.GetRpcStatus()?.GetDetail<BadRequest>()?.FieldViolations ?? [];
}
