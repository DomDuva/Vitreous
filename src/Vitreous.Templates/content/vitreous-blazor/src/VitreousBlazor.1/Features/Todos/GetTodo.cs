using Vitreous;
using Vitreous.Abstractions;
#if (UseCaching)
using Vitreous.Caching.Abstractions;
#endif

namespace VitreousBlazor._1.Features.Todos;

#if (UseCaching)
// ICacheableQuery: the caching behavior returns the stored result for CacheKey and only runs the
// handler on a miss. CompleteTodoCommand evicts the key when the todo changes.
public sealed record GetTodoQuery(Guid Id) : ICacheableQuery<TodoDto>
{
    public static string CacheKeyFor(Guid id) => $"todos:{id}";

    public string CacheKey => CacheKeyFor(Id);
    public TimeSpan? AbsoluteExpiration => TimeSpan.FromMinutes(5);
    public TimeSpan? SlidingExpiration => null;
}
#else
public sealed record GetTodoQuery(Guid Id) : IQuery<TodoDto>;
#endif

public sealed class GetTodoHandler(TodoStore store) : IQueryHandler<GetTodoQuery, TodoDto>
{
    public ValueTask<Result<TodoDto>> Handle(GetTodoQuery query, CancellationToken ct = default) =>
        new(store.Find(query.Id) is { } todo ? todo : Error.NotFound($"Todo {query.Id} was not found."));
}
