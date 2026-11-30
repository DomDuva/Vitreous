using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Vitreous.Abstractions;
using VitreousClean._1.Application.Orders;
using VitreousClean._1.Domain.Orders;
using VitreousClean._1.Web.Common;

namespace VitreousClean._1.Web.Pages.Orders;

/// <summary>
/// A page model turns a request into a message, and its Result into the page. A new use case in
/// Application adds a page, or a handler on one, in Pages/Orders.
/// </summary>
public sealed class IndexModel(ISender sender) : PageModel
{
    public IReadOnlyList<OrderDto> Orders { get; private set; } = [];

    public OrderStatus? Status { get; private set; }

    // GET /?status=Placed
    public async Task<IActionResult> OnGetAsync(OrderStatus? status, CancellationToken ct)
    {
        var stream = await sender.CreateStream(new ListOrdersQuery(status), ct);
        if (stream.IsFailure)
            return stream.Error.ToErrorView(ViewData);

        // A page renders the whole list, so read the stream to the end first.
        var orders = new List<OrderDto>();
        await foreach (var order in stream.Value.WithCancellation(ct))
            orders.Add(order);

        (Orders, Status) = (orders, status);
        return Page();
    }
}
