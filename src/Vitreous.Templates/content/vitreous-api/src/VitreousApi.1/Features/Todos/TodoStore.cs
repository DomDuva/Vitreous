using System.Collections.Concurrent;

namespace VitreousApi._1.Features.Todos;

/// <summary>
/// Keeps the todos in memory: EF Core isn't AOT-compatible. To use a database with Native AOT, call
/// it through a data access library that is, such as Npgsql or Microsoft.Data.Sqlite directly.
/// </summary>
public sealed class TodoStore
{
    private readonly ConcurrentDictionary<Guid, TodoDto> _todos = new();

    public TodoDto Add(string title)
    {
        var todo = new TodoDto(Guid.NewGuid(), title, Done: false);
        _todos[todo.Id] = todo;
        return todo;
    }

    public TodoDto? Find(Guid id) => _todos.GetValueOrDefault(id);

    public bool Complete(Guid id)
    {
        while (_todos.TryGetValue(id, out var todo))
        {
            if (_todos.TryUpdate(id, todo with { Done = true }, todo))
                return true;
        }

        return false;
    }

    public IEnumerable<TodoDto> All() => _todos.Values.OrderBy(static t => t.Title, StringComparer.Ordinal);
}
