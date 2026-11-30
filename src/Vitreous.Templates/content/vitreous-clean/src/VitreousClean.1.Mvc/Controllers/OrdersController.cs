using Microsoft.AspNetCore.Mvc;
using Vitreous.Abstractions;
using VitreousClean._1.Application.Orders;
using VitreousClean._1.Domain.Orders;
using VitreousClean._1.Mvc.Common;

namespace VitreousClean._1.Mvc.Controllers;

/// <summary>
/// Turns requests into messages, and their Results into views. A new use case in Application adds
/// an action here, and a view in Views/Orders.
/// </summary>
public sealed class OrdersController(ISender sender) : Controller
{
    // GET /?status=Placed
    public async Task<IActionResult> Index(OrderStatus? status, CancellationToken ct)
    {
        var stream = await sender.CreateStream(new ListOrdersQuery(status), ct);
        if (stream.IsFailure)
            return stream.Error.ToErrorView(ViewData);

        // A view renders the whole list, so read the stream to the end first.
        var orders = new List<OrderDto>();
        await foreach (var order in stream.Value.WithCancellation(ct))
            orders.Add(order);

        ViewData["Status"] = status;
        return View(orders);
    }

    // GET /Orders/Details/{id}
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var order = await sender.Send(new GetOrderQuery(id), ct);
        return order.IsSuccess ? View(order.Value) : order.Error.ToErrorView(ViewData);
    }

    // GET /Orders/Place
    public IActionResult Place() =>
        View(new PlaceOrderCommand("", "EUR", [new PlaceOrderLine("", 1, 0m)]));

    // POST /Orders/Place
    [HttpPost]
    public async Task<IActionResult> Place(PlaceOrderCommand command, CancellationToken ct)
    {
        // Only model binding errors can be here, such as a quantity that isn't a number. The
        // validator and the domain check the rest when the command is sent.
        if (!ModelState.IsValid)
            return View(command);

        var placed = await sender.Send(command, ct);
        if (placed.IsFailure)
            return ModelState.AddErrors(placed.Error) ? View(command) : placed.Error.ToErrorView(ViewData);

        // Post/Redirect/Get: the browser ends on a GET, so a refresh doesn't place the order again.
        return RedirectToAction(nameof(Details), new { id = placed.Value });
    }

    // POST /Orders/Ship/{id}
    [HttpPost]
    public async Task<IActionResult> Ship(Guid id, CancellationToken ct)
    {
        // An order ships only once: the second time, the domain returns Error.Conflict (a 409 page).
        var shipped = await sender.Send(new ShipOrderCommand(id), ct);
        return shipped.IsSuccess ? RedirectToAction(nameof(Details), new { id }) : shipped.Error.ToErrorView(ViewData);
    }
}
