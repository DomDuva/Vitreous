using Vitreous;
using Vitreous.Abstractions;

namespace VitreousBlazor._1.Features.Todos;

// A page renders the whole list at once, so this query returns a list. For an API that writes
// items as they arrive, make it an IStreamQuery<TodoDto> instead.
public sealed record ListTodosQuery : IQuery<IReadOnlyList<TodoDto>>;

public sealed class ListTodosHandler(TodoStore store) : IQueryHandler<ListTodosQuery, IReadOnlyList<TodoDto>>
{
    public ValueTask<Result<IReadOnlyList<TodoDto>>> Handle(ListTodosQuery query, CancellationToken ct = default) =>
        new(Result<IReadOnlyList<TodoDto>>.Ok([.. store.All()]));
}
