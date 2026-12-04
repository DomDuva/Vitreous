namespace VitreousAgent._1.Features.Todos;

public sealed record Todo(int Id, string Title, DateOnly? Due, bool Done);

/// <summary>
/// The to-do list, in memory, with a few to start from. Replace it with a DbContext (EF Core) when
/// the list has to outlive the app.
/// </summary>
public sealed class TodoStore
{
    private readonly List<Todo> _todos =
    [
        new(1, "Renew the car insurance", DateOnly.FromDateTime(DateTime.Today.AddDays(3)), false),
        new(2, "Book the dentist", null, false),
        new(3, "Send the invoice to Acme", DateOnly.FromDateTime(DateTime.Today.AddDays(-1)), true),
    ];

    public IReadOnlyList<Todo> All()
    {
        lock (_todos) return _todos.ToArray();
    }

    public Todo? Find(int id)
    {
        lock (_todos) return _todos.FirstOrDefault(t => t.Id == id);
    }

    public Todo Add(string title, DateOnly? due)
    {
        lock (_todos)
        {
            var todo = new Todo(_todos.Count == 0 ? 1 : _todos.Max(t => t.Id) + 1, title, due, false);
            _todos.Add(todo);
            return todo;
        }
    }

    public void Replace(Todo todo)
    {
        lock (_todos) _todos[_todos.FindIndex(t => t.Id == todo.Id)] = todo;
    }

    public void Remove(int id)
    {
        lock (_todos) _todos.RemoveAll(t => t.Id == id);
    }
}
