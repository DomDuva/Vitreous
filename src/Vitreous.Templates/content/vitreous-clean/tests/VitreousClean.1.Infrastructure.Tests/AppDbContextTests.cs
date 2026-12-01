#if (DbSqlite)
using Microsoft.Data.Sqlite;
#endif
using Microsoft.EntityFrameworkCore;
using Vitreous.Abstractions;
using VitreousClean._1.Domain;
using VitreousClean._1.Domain.Orders;
using VitreousClean._1.Infrastructure.Persistence;
#if (ServerDatabase)
using VitreousClean._1.Tests;
#endif

namespace VitreousClean._1.Infrastructure.Tests;

#if (DbSqlite)
/// <summary>
/// The mapping and the event publishing of <see cref="AppDbContext"/>, on SQLite in memory: the
/// database lives as long as its connection. The published domain events are recorded.
/// </summary>
public sealed class AppDbContextTests : IPublisher, IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
#else
/// <summary>
/// The mapping and the event publishing of <see cref="AppDbContext"/>, on the real database
/// provider: a database of its own on the <see cref="DatabaseServer"/>. The published domain
/// events are recorded.
/// </summary>
public sealed class AppDbContextTests(DatabaseServer server) : IPublisher, IAsyncLifetime
{
    private readonly string _connectionString = server.NewDatabase();
#endif
    private readonly List<INotification> _published = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // Whole seconds: some databases store fewer fractional digits than DateTimeOffset has.
    private static readonly DateTimeOffset PlacedAt = new(2026, 3, 14, 9, 26, 53, TimeSpan.Zero);

    [Fact]
    public async Task An_order_is_read_back_with_its_lines_and_values()
    {
        var order = PlaceOrder(("Keyboard", 2, 49.90m), ("Mouse", 1, 19.99m));
        await Save(order);

        await using var db = CreateContext();
        var stored = await db.Orders.SingleAsync(o => o.Id == order.Id, Ct);

        Assert.Equal("ada@example.com", stored.CustomerEmail);
        Assert.Equal(OrderStatus.Placed, stored.Status);
        Assert.Equal(PlacedAt, stored.PlacedAt);
        Assert.Null(stored.ShippedAt);
        Assert.Equal(
            [("Keyboard", 2, 49.90m, "EUR"), ("Mouse", 1, 19.99m, "EUR")],
            stored.Lines.Select(static l => (l.Product, l.Quantity, l.UnitPrice.Amount, l.UnitPrice.Currency)).OrderBy(static l => l.Product));
        Assert.Equal(Money.Create(119.79m, "EUR").Value, stored.Total);
    }

    [Fact]
    public async Task Domain_events_are_published_once_the_order_is_saved()
    {
        var order = PlaceOrder(("Keyboard", 1, 49.90m));

        await using var db = CreateContext();
        db.Orders.Add(order);
        await db.SaveChangesAsync(Ct);
        await db.SaveChangesAsync(Ct); // the events were taken by the first save

        var placed = Assert.Single(_published);
        Assert.Equal(new OrderPlaced(order.Id, "ada@example.com", Money.Create(49.90m, "EUR").Value), placed);
    }

    [Fact]
    public async Task A_change_that_conflicts_with_another_is_neither_saved_nor_published()
    {
        var order = PlaceOrder(("Keyboard", 1, 49.90m));
        await Save(order);
        _published.Clear();

        // Both read the order while it is placed; the second save finds its status changed.
        await using var first  = CreateContext();
        await using var second = CreateContext();
        var firstCopy  = await first.Orders.SingleAsync(Ct);
        var secondCopy = await second.Orders.SingleAsync(Ct);

        firstCopy.Ship(PlacedAt.AddHours(1));
        await first.SaveChangesAsync(Ct);

        secondCopy.Ship(PlacedAt.AddHours(2));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Ct));

        Assert.Single(_published);
        await using var db = CreateContext();
        Assert.Equal(PlacedAt.AddHours(1), (await db.Orders.SingleAsync(Ct)).ShippedAt);
    }

    public async ValueTask InitializeAsync()
    {
#if (DbSqlite)
        await _connection.OpenAsync(Ct);
#endif
        await using var db = CreateContext();
        await db.Database.EnsureCreatedAsync(Ct);
    }

#if (DbSqlite)
    public ValueTask DisposeAsync() => _connection.DisposeAsync();
#else
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
#endif

    // A new context for each step, so a read sees what was saved, not what a context still tracks.
    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
#if (DbSqlite)
        options.UseSqlite(_connection);
#elif (DbPostgres)
        options.UseNpgsql(_connectionString);
#elif (DbSqlServer)
        options.UseSqlServer(_connectionString);
#elif (DbMySql)
        options.UseMySQL(_connectionString);
#endif

        return new AppDbContext(options.Options, this);
    }

    private static Order PlaceOrder(params (string Product, int Quantity, decimal UnitPrice)[] lines) =>
        Order.Place(
                "ada@example.com",
                lines.Select(static l => OrderLine.Create(l.Product, l.Quantity, Money.Create(l.UnitPrice, "EUR").Value).Value).ToList(),
                PlacedAt)
            .Value;

    private async Task Save(Order order)
    {
        await using var db = CreateContext();
        db.Orders.Add(order);
        await db.SaveChangesAsync(Ct);
    }

    ValueTask IPublisher.Publish<TNotification>(TNotification notification, CancellationToken ct)
    {
        _published.Add(notification);
        return ValueTask.CompletedTask;
    }
}
