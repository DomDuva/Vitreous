using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Vitreous.Abstractions;
using VitreousRazor._1.Common;

namespace VitreousRazor._1.Features.Todos;

public sealed class CreateModel(ISender sender) : PageModel
{
    // The form fields are Input.Title and so on, bound straight to the command.
    [BindProperty]
    public CreateTodoCommand? Input { get; set; }

    // GET /Todos/Create
    public void OnGet()
    {
    }

    // POST /Todos/Create
    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        // Only model binding errors can be here, such as a value of the wrong type. The validator
        // checks the rest when the command is sent.
        if (!ModelState.IsValid || Input is null)
            return Page();

        var created = await sender.Send(Input, ct);
        if (created.IsFailure)
            return ModelState.AddErrors(created.Error, prefix: nameof(Input)) ? Page() : created.Error.ToErrorView(ViewData);

        // Post/Redirect/Get: the browser ends on a GET, so a refresh doesn't post the form again.
        return RedirectToPage("Details", new { created.Value.Id });
    }
}
