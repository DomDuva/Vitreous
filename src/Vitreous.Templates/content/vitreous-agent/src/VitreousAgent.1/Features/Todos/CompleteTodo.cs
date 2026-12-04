using Vitreous;
using Vitreous.Abstractions;
using Vitreous.Agents;

namespace VitreousAgent._1.Features.Todos;

/// <summary>Marks a to-do as done. Find its id with list_todos first.</summary>
/// <param name="Id">The id of the to-do, from list_todos.</param>
[AgentTool(SupportsDryRun = true)]
public sealed record CompleteTodoCommand(int Id) : ICommand<Todo>;

public sealed class CompleteTodoHandler(TodoStore store) : ICommandHandler<CompleteTodoCommand, Todo>
{
    public ValueTask<Result<Todo>> Handle(CompleteTodoCommand command, CancellationToken ct = default)
    {
        if (store.Find(command.Id) is not { } todo)
            return ValueTask.FromResult<Result<Todo>>(Error.NotFound($"There is no to-do {command.Id}. Use list_todos to find the id."));
        if (todo.Done)
            return ValueTask.FromResult<Result<Todo>>(Error.Conflict($"\"{todo.Title}\" is already done."));

        var done = todo with { Done = true };

        // A preview (the approval prompt) reports what would happen and changes nothing.
        if (AgentToolCall.Current is { IsDryRun: true })
            return ValueTask.FromResult<Result<Todo>>(done);

        store.Replace(done);
        return ValueTask.FromResult<Result<Todo>>(done);
    }
}
