using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Trysac.EfcoreTenantIsolation.Tests;

/// <summary>A tenant-owned order.</summary>
public sealed class Order : ITenantOwned
{
    /// <summary>The primary key.</summary>
    public int Id { get; set; }

    /// <summary>The owning tenant.</summary>
    public string TenantId { get; set; } = string.Empty;

    /// <summary>A free-form note.</summary>
    public string? Note { get; set; }

    /// <summary>The order's lines.</summary>
    public List<OrderLine> Lines { get; set; } = [];
}

/// <summary>A tenant-owned order line.</summary>
public sealed class OrderLine : ITenantOwned
{
    /// <summary>The primary key.</summary>
    public int Id { get; set; }

    /// <summary>The owning tenant.</summary>
    public string TenantId { get; set; } = string.Empty;

    /// <summary>The parent order's key.</summary>
    public int OrderId { get; set; }

    /// <summary>The stock keeping unit.</summary>
    public string Sku { get; set; } = "sku";

    /// <summary>The parent order.</summary>
    public Order Order { get; set; } = null!;
}

/// <summary>A table shared by every tenant.</summary>
public sealed class GlobalSetting
{
    /// <summary>The primary key.</summary>
    public int Id { get; set; }

    /// <summary>The setting's value.</summary>
    public string Value { get; set; } = string.Empty;
}

/// <summary>An entity that hides the tenant property behind an explicit interface implementation.</summary>
public sealed class BrokenTenantEntity : ITenantOwned
{
    /// <summary>The primary key.</summary>
    public int Id { get; set; }

    string ITenantOwned.TenantId { get; set; } = string.Empty;
}

/// <summary>A SQLite context with the full isolation pipeline installed.</summary>
public sealed class ShopContext : DbContext
{
    private static readonly TenantSaveChangesInterceptor SaveChangesInterceptor = new();
    private readonly SqliteConnection _connection;
    private readonly TenantIsolationOptions _options;

    /// <summary>Creates a context over its own in-memory database.</summary>
    /// <param name="options">The isolation options; the defaults apply when null.</param>
    public ShopContext(TenantIsolationOptions? options = null)
        : this(new SqliteConnection("DataSource=:memory:"), options)
    {
    }

    /// <summary>Creates a context over a shared connection.</summary>
    /// <param name="connection">The connection; it must stay open for the context's lifetime.</param>
    /// <param name="options">The isolation options; the defaults apply when null.</param>
    public ShopContext(SqliteConnection connection, TenantIsolationOptions? options = null)
    {
        _connection = connection;
        _options = options ?? new TenantIsolationOptions();
        _connection.Open();
    }

    /// <summary>The tenant-owned orders.</summary>
    public DbSet<Order> Orders => Set<Order>();

    /// <summary>The tenant-owned order lines.</summary>
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();

    /// <summary>The shared settings.</summary>
    public DbSet<GlobalSetting> GlobalSettings => Set<GlobalSetting>();

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlite(_connection);
        optionsBuilder.AddInterceptors(SaveChangesInterceptor, new TenantCommandInterceptor(this, _options));
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyTenantIsolation();
}

/// <summary>A SQLite context without any isolation, used to prove the leak suite detects leaks.</summary>
public sealed class UnfilteredShopContext : DbContext
{
    private readonly SqliteConnection _connection;

    /// <summary>Creates a context over a shared connection.</summary>
    /// <param name="connection">The connection; it must stay open for the context's lifetime.</param>
    public UnfilteredShopContext(SqliteConnection connection)
    {
        _connection = connection;
        _connection.Open();
    }

    /// <summary>The tenant-owned orders.</summary>
    public DbSet<Order> Orders => Set<Order>();

    /// <summary>The tenant-owned order lines.</summary>
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();

    /// <summary>The shared settings.</summary>
    public DbSet<GlobalSetting> GlobalSettings => Set<GlobalSetting>();

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlite(_connection);
}

/// <summary>A SQLite context whose tenant entity is broken on purpose.</summary>
public sealed class BrokenContext : DbContext
{
    private readonly SqliteConnection _connection;

    /// <summary>Creates a context over a shared connection.</summary>
    /// <param name="connection">The connection; it must stay open for the context's lifetime.</param>
    public BrokenContext(SqliteConnection connection)
    {
        _connection = connection;
        _connection.Open();
    }

    /// <summary>The broken entity set.</summary>
    public DbSet<BrokenTenantEntity> Broken => Set<BrokenTenantEntity>();

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlite(_connection);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyTenantIsolation();
}

/// <summary>A PostgreSQL context used only by the conformance test.</summary>
public sealed class PostgresShopContext : DbContext
{
    private readonly string _connectionString;

    /// <summary>Creates a context over the given connection string.</summary>
    /// <param name="connectionString">The PostgreSQL connection string.</param>
    public PostgresShopContext(string connectionString) => _connectionString = connectionString;

    /// <summary>The tenant-owned orders.</summary>
    public DbSet<Order> Orders => Set<Order>();

    /// <summary>The tenant-owned order lines.</summary>
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();

    /// <summary>The shared settings.</summary>
    public DbSet<GlobalSetting> GlobalSettings => Set<GlobalSetting>();

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseNpgsql(_connectionString);
        optionsBuilder.AddInterceptors(
            new TenantSaveChangesInterceptor(), new TenantCommandInterceptor(this));
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyTenantIsolation();
}

/// <summary>Shared seeding of the shop model for the leak suite.</summary>
internal static class ShopSeed
{
    /// <summary>Seeds one order with one line for the given tenant.</summary>
    /// <param name="context">The context to seed.</param>
    /// <param name="tenant">The tenant to seed for.</param>
    internal static async Task SeedAsync(DbContext context, string tenant)
    {
        context.Add(new Order
        {
            Note = $"note-{tenant}",
            Lines = [new OrderLine { Sku = $"sku-{tenant}" }],
        });
        await context.SaveChangesAsync();
    }
}
