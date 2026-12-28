using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SmartInventory.Identity.Infrastructure.Data.Context;
using SmartInventory.Infrastructure.Data.Context;
using SmartInventory.Seeds;
using System.Buffers.Text;
using System.Security.Cryptography;

Console.WriteLine("SmartInventory Product Seeder");
Console.WriteLine($"Env: {Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production"}");

// Build configuration — layered: base → environment override → env vars
var configuration = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
    .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production"}.json", optional: true, reloadOnChange: false)
    .AddEnvironmentVariables()
    .Build();

var connectionString = configuration.GetConnectionString("SmartInventoryDb")
    ?? throw new InvalidOperationException("Connection string 'SmartInventoryDb' not found.");

Console.WriteLine("Starting seed...");

var dataDir = Path.Combine(AppContext.BaseDirectory, "Data");

var authOptions = new DbContextOptionsBuilder<AuthDbContext>()
    .UseSqlServer(connectionString)
    .Options;
var smartInventoryOptions = new DbContextOptionsBuilder<SmartInventoryDbContext>()
                .UseSqlServer(connectionString)
                .Options;

using var authContext= new AuthDbContext(authOptions);
using var dbContext = new SmartInventoryDbContext(smartInventoryOptions);

await authContext.Database.MigrateAsync();
await dbContext.Database.MigrateAsync();

var seeders = new Dictionary<string, Func<Task>>(StringComparer.OrdinalIgnoreCase)
{
    [nameof(UserSeeder)]               = () => new UserSeeder(authContext).Seed(Path.Combine(dataDir, "users.json")),
    [nameof(TenantSeeder)]             = () => new TenantSeeder(authContext).Seed(Path.Combine(dataDir, "tenants.json")),
    [nameof(TenantMembershipSeeder)]   = () => new TenantMembershipSeeder(authContext).Seed(Path.Combine(dataDir, "tenant_memberships.json")),
    [nameof(TenantRequestSeeder)]      = () => new TenantRequestSeeder(authContext).Seed(Path.Combine(dataDir, "tenant_requests.json")),
    [nameof(TenantInvitationsSeeder)]  = () => new TenantInvitationsSeeder(authContext).Seed(Path.Combine(dataDir, "tenant_invitations.json")),
    [nameof(ProductSeeder)]            = () => new ProductSeeder(dbContext).Seed(Path.Combine(dataDir, "products.json")),
    [nameof(WarehouseSeeder)]          = () => new WarehouseSeeder(dbContext).Seed(Path.Combine(dataDir, "warehouses.json")),
    [nameof(StockSeeder)]              = () => new StockSeeder(dbContext).Seed(Path.Combine(dataDir, "stocks.json")),    
    [nameof(StockTransactionSeeder)]   = () => new StockTransactionSeeder(dbContext).Seed(Path.Combine(dataDir, "stock_transactions.json")),
    [nameof(SupplierSeeder)]           = () => new SupplierSeeder(dbContext).Seed(Path.Combine(dataDir, "suppliers.json")),
    [nameof(PurchaseOrderSeeder)]      = () => new PurchaseOrderSeeder(dbContext).Seed(Path.Combine(dataDir, "purchase_orders.json")),
    [nameof(PurchaseOrderItemsSeeder)] = () => new PurchaseOrderItemsSeeder(dbContext).Seed(Path.Combine(dataDir, "purchase_order_items.json")),
};

if (args.Length == 0)
{
    Console.WriteLine("No command provided. Seeding all by default...");
    await DatabaseSeeder.SeedAllAsync(authContext, dbContext);
}
else
{
    var command = args[0];
    if (seeders.TryGetValue(command, out var seed))
    {
        await seed();
    }
    else
    {
        Console.WriteLine($"Unknown command: '{command}'. Available seeders: {string.Join(", ", seeders.Keys)}");
    }
}

Console.WriteLine("Seed completed.");
