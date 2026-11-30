using Microsoft.AspNetCore.Mvc;
using Vitreous.Abstractions;
using VitreousMvc._1.Common;

namespace VitreousMvc._1.Features.Todos;

/// <summary>
/// Turns requests into messages, and their Results into views. The handlers are the same as in an
/// API: only this mapping is MVC. The views are in this folder, next to the controller.
/// </summary>
public sealed class TodosController(ISender sender) : Controller
{
    // GET /
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var todos = await sender.Send(new ListTodosQuery(), ct);
        return todos.IsSuccess ? View(todos.Value) : todos.Error.ToErrorView(ViewData);
    }

    // GET /Todos/Details/{id}
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var todo = await sender.Send(new GetTodoQuery(id), ct);
        return todo.IsSuccess ? View(todo.Value) : todo.Error.ToErrorView(ViewData);
    }

    // GET /Todos/Create
    public IActionResult Create() => View();

    // POST /Todos/Create
    [HttpPost]
    public async Task<IActionResult> Create(CreateTodoCommand command, CancellationToken ct)
    {
        // Only model binding errors can be here, such as a value of the wrong type. The validator
        // checks the rest when the command is sent.
        if (!ModelState.IsValid)
            return View(command);

        var created = await sender.Send(command, ct);
        if (created.IsFailure)
            return ModelState.AddErrors(created.Error) ? View(command) : created.Error.ToErrorView(ViewData);

        // Post/Redirect/Get: the browser ends on a GET, so a refresh doesn't post the form again.
        return RedirectToAction(nameof(Details), new { created.Value.Id });
    }

    // POST /Todos/Complete/{id}
    [HttpPost]
    public async Task<IActionResult> Complete(Guid id, CancellationToken ct)
    {
        var completed = await sender.Send(new CompleteTodoCommand(id), ct);
        return completed.IsSuccess ? RedirectToAction(nameof(Details), new { id }) : completed.Error.ToErrorView(ViewData);
    }
}
