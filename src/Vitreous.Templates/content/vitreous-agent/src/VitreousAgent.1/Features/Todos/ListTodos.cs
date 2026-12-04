using Vitreous;
using Vitreous.Abstractions;
using Vitreous.Agents;

namespace VitreousAgent._1.Features.Todos;

// The doc comments are the tool's prompt: the model reads them to decide when and how to call it.

/// <summary>
/// Lists the user's to-dos with their ids, due dates and whether they are done. Call it first to
/// find the id of a to-do before you complete or delete it.
/// </summary>
/// <param name="IncludeDone">Whether to include the to-dos that are already done.</param>
/// <param name="Limit">The most to-dos to return, from 1 to 50.</param>
[AgentTool]   // a query: risk Read, no approval
public sealed record ListTodosQuery(bool IncludeDone = false, int Limit = 20) : IQuery<TodoList>;

/// <param name="Todos">The to-dos, the ones due first.</param>
/// <param name="Total">How many to-dos match, also beyond the limit.</param>
public sealed record TodoList(IReadOnlyList<Todo> Todos, int Total);

public sealed class ListTodosHandler(TodoStore store) : IQueryHandler<ListTodosQuery, TodoList>
{
    public ValueTask<Result<TodoList>> Handle(ListTodosQuery query, CancellationToken ct = default)
    {
        if (query.Limit is < 1 or > 50)
        {
            return ValueTask.FromResult<Result<TodoList>>(Error.Validation(
                "The limit must be from 1 to 50.",
                new Dictionary<string, string[]> { ["limit"] = ["Use a number from 1 to 50."] }));
        }

        var matching = store.All()
            .Where(t => query.IncludeDone || !t.Done)
            .OrderBy(t => t.Due ?? DateOnly.MaxValue)
            .ToList();

        return ValueTask.FromResult<Result<TodoList>>(new TodoList(matching.Take(query.Limit).ToList(), matching.Count));
    }
}
