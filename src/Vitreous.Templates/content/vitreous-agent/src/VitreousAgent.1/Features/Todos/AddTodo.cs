using Vitreous;
using Vitreous.Abstractions;
using Vitreous.Agents;

namespace VitreousAgent._1.Features.Todos;

/// <summary>Adds a to-do to the user's list. Use it when the user asks you to remember something to do.</summary>
/// <param name="Title">What to do, in a few words, like "Book the dentist".</param>
/// <param name="Due">The day it is due, as yyyy-MM-dd, or null when it has no due date.</param>
[AgentTool]   // a command: risk Write, so the user approves each call
public sealed record AddTodoCommand(string Title, DateOnly? Due = null) : ICommand<Todo>;

public sealed class AddTodoHandler(TodoStore store) : ICommandHandler<AddTodoCommand, Todo>
{
    public ValueTask<Result<Todo>> Handle(AddTodoCommand command, CancellationToken ct = default)
    {
        // Expected failures are returned as errors, never thrown: the model reads them and can
        // fix its arguments.
        if (string.IsNullOrWhiteSpace(command.Title))
        {
            return ValueTask.FromResult<Result<Todo>>(Error.Validation(
                "A to-do needs a title.",
                new Dictionary<string, string[]> { ["title"] = ["Say what to do, in a few words."] }));
        }

        return ValueTask.FromResult<Result<Todo>>(store.Add(command.Title.Trim(), command.Due));
    }
}
