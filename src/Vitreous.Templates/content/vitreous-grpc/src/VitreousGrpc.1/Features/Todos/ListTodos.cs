using System.Runtime.CompilerServices;
using Vitreous.Abstractions;

namespace VitreousGrpc._1.Features.Todos;

// A stream query returns its items one at a time (IAsyncEnumerable). The ListTodos call streams
// them to the client as they come, so a long list never sits in memory all at once.
public sealed record ListTodosQuery : IStreamQuery<TodoDto>;

public sealed class ListTodosHandler(TodoStore store) : StreamQueryHandler<ListTodosQuery, TodoDto>
{
    protected override async IAsyncEnumerable<TodoDto> Stream(
        ListTodosQuery query,
        [EnumeratorCancellation] CancellationToken ct)
    {
        foreach (var todo in store.All())
        {
            await Task.Yield(); // a database query awaits each row here
            yield return todo;
        }
    }
}
