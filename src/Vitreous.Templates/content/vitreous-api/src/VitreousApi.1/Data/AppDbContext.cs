using Microsoft.EntityFrameworkCore;
using VitreousApi._1.Features.Todos;

namespace VitreousApi._1.Data;

/// <summary>
/// The app's EF Core context. Handlers take it as a dependency and use it directly: a DbContext
/// already is a unit of work, and each <see cref="DbSet{TEntity}"/> a repository. Each feature maps
/// its own entities (an IEntityTypeConfiguration next to them).
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Todo> Todos => Set<Todo>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
