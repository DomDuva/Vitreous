using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Vitreous.Abstractions;
using VitreousRazor._1.Common;

namespace VitreousRazor._1.Features.Todos;

public sealed class DetailsModel(ISender sender) : PageModel
{
    public TodoDto Todo { get; private set; } = null!;

    // GET /Todos/Details/{id}
    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        var todo = await sender.Send(new GetTodoQuery(id), ct);
        if (todo.IsFailure)
            return todo.Error.ToErrorView(ViewData);

        Todo = todo.Value;
        return Page();
    }

    // POST /Todos/Details/{id}?handler=Complete
    public async Task<IActionResult> OnPostCompleteAsync(Guid id, CancellationToken ct)
    {
        var completed = await sender.Send(new CompleteTodoCommand(id), ct);
        return completed.IsSuccess ? RedirectToPage(new { id }) : completed.Error.ToErrorView(ViewData);
    }
}
