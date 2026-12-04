using Vitreous;
using Vitreous.Abstractions;
using Vitreous.Agents;

namespace VitreousAgent._1.Features.Todos;

/// <summary>
/// Deletes a to-do for good. Only use it when the user asks to delete or remove one; to finish a
/// to-do, use complete_todo instead.
/// </summary>
/// <param name="Id">The id of the to-do, from list_todos.</param>
[AgentTool(Risk = ToolRisk.Destructive, SupportsDryRun = true)]   // can't be undone
public sealed record DeleteTodoCommand(int Id) : ICommand<string>;

public sealed class DeleteTodoHandler(TodoStore store) : ICommandHandler<DeleteTodoCommand, string>
{
    public ValueTask<Result<string>> Handle(DeleteTodoCommand command, CancellationToken ct = default)
    {
        if (store.Find(command.Id) is not { } todo)
            return ValueTask.FromResult<Result<string>>(Error.NotFound($"There is no to-do {command.Id}. Use list_todos to find the id."));

        if (AgentToolCall.Current is { IsDryRun: true })
            return ValueTask.FromResult<Result<string>>($"Would delete \"{todo.Title}\".");

        store.Remove(todo.Id);
        return ValueTask.FromResult<Result<string>>($"Deleted \"{todo.Title}\".");
    }
}
