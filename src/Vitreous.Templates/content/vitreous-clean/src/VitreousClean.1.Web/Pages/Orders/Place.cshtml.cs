using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Vitreous.Abstractions;
using VitreousClean._1.Application.Orders;
using VitreousClean._1.Web.Common;

namespace VitreousClean._1.Web.Pages.Orders;

public sealed class PlaceModel(ISender sender) : PageModel
{
    // The form fields are Input.CustomerEmail and so on, bound straight to the command.
    [BindProperty]
    public PlaceOrderCommand Input { get; set; } = new("", "EUR", [new PlaceOrderLine("", 1, 0m)]);

    // GET /Orders/Place
    public void OnGet()
    {
    }

    // POST /Orders/Place
    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        // Only model binding errors can be here, such as a quantity that isn't a number. The
        // validator and the domain check the rest when the command is sent.
        if (!ModelState.IsValid)
            return Page();

        var placed = await sender.Send(Input, ct);
        if (placed.IsFailure)
            return ModelState.AddErrors(placed.Error, prefix: nameof(Input)) ? Page() : placed.Error.ToErrorView(ViewData);

        // Post/Redirect/Get: the browser ends on a GET, so a refresh doesn't place the order again.
        return RedirectToPage("Details", new { id = placed.Value });
    }
}
