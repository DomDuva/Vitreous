using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Vitreous.Abstractions;
using VitreousClean._1.Application.Orders;
using VitreousClean._1.Web.Common;

namespace VitreousClean._1.Web.Pages.Orders;

public sealed class DetailsModel(ISender sender) : PageModel
{
    public OrderDto Order { get; private set; } = null!;

    // GET /Orders/Details/{id}
    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        var order = await sender.Send(new GetOrderQuery(id), ct);
        if (order.IsFailure)
            return order.Error.ToErrorView(ViewData);

        Order = order.Value;
        return Page();
    }

    // POST /Orders/Details/{id}?handler=Ship
    public async Task<IActionResult> OnPostShipAsync(Guid id, CancellationToken ct)
    {
        // An order ships only once: the second time, the domain returns Error.Conflict (a 409 page).
        var shipped = await sender.Send(new ShipOrderCommand(id), ct);
        return shipped.IsSuccess ? RedirectToPage(new { id }) : shipped.Error.ToErrorView(ViewData);
    }
}
