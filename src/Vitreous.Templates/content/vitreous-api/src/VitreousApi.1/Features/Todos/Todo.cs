using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VitreousApi._1.Features.Todos;

/// <summary>A todo as the database stores it. The handlers return it as a <see cref="TodoDto"/>.</summary>
public sealed class Todo
{
    public const int MaxTitleLength = 200;

    public Guid Id { get; init; }
    public required string Title { get; set; }
    public bool Done { get; set; }

    public TodoDto ToDto() => new(Id, Title, Done);
}

// The feature owns its table: AppDbContext applies every configuration in the project.
internal sealed class TodoConfiguration : IEntityTypeConfiguration<Todo>
{
    public void Configure(EntityTypeBuilder<Todo> todo)
    {
        todo.ToTable("Todos");
        todo.Property(t => t.Id).ValueGeneratedNever();
        todo.Property(t => t.Title).HasMaxLength(Todo.MaxTitleLength);
    }
}
