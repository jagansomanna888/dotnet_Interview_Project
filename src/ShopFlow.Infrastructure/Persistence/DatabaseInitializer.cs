using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Products;
using ShopFlow.Domain.Users;
using ShopFlow.Domain.ValueObjects;
using EmailAddress = ShopFlow.Domain.ValueObjects.Email;   // using alias (Handbook §9.7): a clear local name for the Email value object

namespace ShopFlow.Infrastructure.Persistence;

/// <summary>
/// Creates/updates the database schema at startup and seeds demo data (Handbook §14.2).
/// Called from Program.cs: <c>await app.Services.InitialiseDatabaseAsync();</c>
/// </summary>
/// <remarks>
/// A static class with an extension method on <see cref="IServiceProvider"/> (Handbook §2.6, §5.4).
/// Running migrations at startup is convenient for a demo. In production with several instances, prefer a separate
/// migration step in the CI/CD pipeline (e.g. an SQL script or a one-off job) so instances do not race (Handbook §19.6).
/// </remarks>
public static class DatabaseInitializer
{
    public static async Task InitialiseDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        // Startup code runs outside any HTTP request, so we create a scope by hand to get scoped services (Handbook §6.11, §11.3).
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<AppDbContext>();
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("ShopFlow.DatabaseInitializer");

        // MIGRATIONS vs EnsureCreated (Handbook §14.2):
        //  * Migrate applies the generated migration classes in order and records them in __EFMigrationsHistory.
        //    This is the correct path once you ran "dotnet ef migrations add".
        //  * EnsureCreated builds the schema straight from the current model and knows nothing about migrations.
        //    It is only a convenience for the very first run, when the migrations folder is still empty.
        //    The two must not be mixed on the same database: after EnsureCreated, Migrate fails ("table already exists").
        // GetMigrations() lists the migration classes compiled into this assembly (no database call).
        if (db.Database.GetMigrations().Any())
        {
            logger.LogInformation("Applying EF Core migrations");
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            logger.LogInformation("No migrations found - creating the schema from the model (EnsureCreated)");
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        await SeedUsersAsync(db, provider.GetRequiredService<IPasswordHasher>(), logger, cancellationToken);
        await SeedProductsAsync(db, logger, cancellationToken);
    }

    private static async Task SeedUsersAsync(AppDbContext db, IPasswordHasher hasher, ILogger logger, CancellationToken ct)
    {
        if (await db.Users.AnyAsync(ct)) return;   // idempotent: seed only into an empty table

        // (email, password, name, role, region) tuples → one loop instead of four copy-pasted blocks (Handbook §5.5).
        (string Email, string Password, string Name, string Role, string Region)[] seeds =
        [
            ("admin@shopflow.local", "Admin@12345", "Asha Admin", Roles.Admin, "South"),
            ("manager.south@shopflow.local", "Manager@12345", "Suresh Manager (South)", Roles.Manager, "South"),
            ("manager.north@shopflow.local", "Manager@12345", "Neha Manager (North)", Roles.Manager, "North"),
            ("customer@shopflow.local", "Customer@12345", "Charan Customer", Roles.Customer, "South")
        ];

        foreach (var (email, password, name, role, region) in seeds)
        {
            // Email.Create returns a Result (Handbook §8.5). Our seed emails are valid, so reading .Value is safe.
            var validEmail = EmailAddress.Create(email).Value;
            // Only the HASH is stored, never the password (Handbook §13.6).
            db.Users.Add(User.Create(validEmail, name, hasher.Hash(password), role, region));
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} demo users", seeds.Length);
    }

    private static async Task SeedProductsAsync(AppDbContext db, ILogger logger, CancellationToken ct)
    {
        // IgnoreQueryFilters: also count soft-deleted rows, so deleting every product does not re-seed demo data.
        if (await db.Products.IgnoreQueryFilters().AnyAsync(ct)) return;

        // Prices in INR. "Webcam" has stock 6: ordering 1 unit drops it to 5 = Product.LowStockThreshold,
        // which raises ProductStockLowDomainEvent – an easy way to see the outbox + e-mail flow (Handbook §18.6).
        (string Name, string Sku, string Category, decimal Price, int Stock, string Description)[] seeds =
        [
            ("Wireless Mouse", "MOUSE-001", "Accessories", 799m, 120, "2.4 GHz wireless mouse with silent clicks."),
            ("Mechanical Keyboard", "KEYB-001", "Accessories", 3499m, 60, "Hot-swappable mechanical keyboard, blue switches."),
            ("27-inch Monitor", "MON-027", "Displays", 15999m, 25, "27-inch QHD IPS monitor, 75 Hz."),
            ("USB-C Hub", "HUB-USBC-7", "Accessories", 1999m, 80, "7-in-1 USB-C hub with HDMI and card reader."),
            ("Laptop Stand", "STAND-001", "Accessories", 1299m, 45, "Aluminium foldable laptop stand."),
            ("Noise-Cancelling Headphones", "HEAD-NC-01", "Audio", 8999m, 30, "Over-ear Bluetooth headphones, 30 h battery."),
            ("HD Webcam", "CAM-HD-01", "Accessories", 2499m, 6, "1080p webcam with built-in microphone. Low stock demo item."),
            ("Portable SSD 1 TB", "SSD-1TB-01", "Storage", 6499m, 40, "1 TB portable NVMe SSD, USB 3.2.")
        ];

        foreach (var s in seeds)
            db.Products.Add(Product.Create(s.Name, s.Sku, s.Category, new Money(s.Price, Money.DefaultCurrency), s.Stock, s.Description));

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} demo products", seeds.Length);
    }
}
