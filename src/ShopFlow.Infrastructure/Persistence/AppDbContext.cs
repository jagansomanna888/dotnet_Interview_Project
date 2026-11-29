using Microsoft.EntityFrameworkCore;
using ShopFlow.Domain.Orders;
using ShopFlow.Domain.Products;
using ShopFlow.Domain.Users;
using ShopFlow.Infrastructure.Persistence.Outbox;

namespace ShopFlow.Infrastructure.Persistence;

/// <summary>
/// The EF Core "session" with the database. It holds the tables (<see cref="DbSet{TEntity}"/>) and the
/// change tracker (Handbook §14.1, §14.3).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Primary constructor (C# 12, Handbook §9.5): the options (connection string, interceptors, retry policy)
/// are passed to the base class.</item>
/// <item>The mapping of each entity is NOT written here. Every entity has its own
/// <c>IEntityTypeConfiguration&lt;T&gt;</c> class in <c>Persistence/Configurations</c>, and
/// <c>ApplyConfigurationsFromAssembly</c> finds them all by reflection (Handbook §10.7). That keeps this class small
/// (Single Responsibility, Handbook §3.1 "S").</item>
/// <item>Lifetime: SCOPED – one context per HTTP request. A DbContext is NOT thread-safe and tracks entities,
/// so it must never be shared between requests (Handbook §11.3, §14.1).
/// We deliberately do not use <c>AddDbContextPool</c>: our interceptors depend on scoped services
/// (<c>ICurrentUser</c>) and a pooled context is reused across requests (Handbook §14.9 "DbContext pooling").</item>
/// </list>
/// </remarks>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    // "=> Set<T>()" instead of "{ get; set; }": EF Core fills the property itself, and this style
    // avoids the nullable-reference-type warning without "= null!" (Handbook §9.1).
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Scans this assembly for every class implementing IEntityTypeConfiguration<T> (Handbook §14.1).
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
