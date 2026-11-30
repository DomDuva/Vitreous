using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Vitreous.Abstractions;
using VitreousRazor._1.Common;

namespace VitreousRazor._1.Features.Todos;

/// <summary>
/// A page model turns a request into a message, and its Result into the page. The handlers are the
/// same as in an API: only this mapping is Razor Pages.
/// </summary>
public sealed class IndexModel(ISender sender) : PageModel
{
    public IReadOnlyList<TodoDto> Todos { get; private set; } = [];

    // GET / and /Todos
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var todos = await sender.Send(new ListTodosQuery(), ct);
        if (todos.IsFailure)
            return todos.Error.ToErrorView(ViewData);

        Todos = todos.Value;
        return Page();
    }
}
