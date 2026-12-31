using SmartInventory.Domain.Entities;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using Xunit;

namespace SmartInventory.IntegrationTests.Infrastructure
{
    // Helpers that add the data a test needs. Without a tenant id, the data belongs to the legacy tenant,
    // which is the one TestAuthHandler signs in to. Pass the values that the assertions of the test depend on.
    public abstract partial class IntegrationTest
    {
        // The Auth tables are not cleared between tests, so tenants and users get a unique suffix.
        protected async Task<Tenant> AddTenantAsync()
        {
            var tenant = Tenant.Create("Other tenant", $"other-{Guid.NewGuid():N}");
            tenant.UpdateStatus(TenantStatus.Active);
            await using var context = CreateAuthDbContext();
            context.Tenants.Add(tenant);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            return tenant;
        }


        /// <summary>Adds a user with a membership. The user cannot log in, because the password hash is not valid.</summary>
        protected async Task<User> AddUserAsync(TenantRole role, Guid? tenantId = null)
        {
            var suffix = Guid.NewGuid().ToString("N");
            var user = User.CreateActive("Existing User", $"existing.{suffix}", $"existing.{suffix}@example.com", "unused-hash");
            await using var context = CreateAuthDbContext();
            context.Users.Add(user);
            context.TenantMemberships.Add(TenantMembership.Create(tenantId ?? SystemTenants.LegacyTenantId, user.Id, role));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            return user;
        }

        protected async Task<Product> AddProductAsync(string sku, decimal minimumStockLevel = 5, decimal reorderPoint = 8,
            bool isActive = true, Guid? tenantId = null)
        {
            var product = Product.Create(sku, $"{sku} name", "Product for integration tests", ProductCategory.Electronics,
                UnitOfMeasure.Piece, minimumStockLevel, reorderPoint, 20, 9.99m, "integration-test");
            if (!isActive)
            {
                product.UpdateDetails(product.Name, product.Description, product.Category, product.UnitOfMeasure,
                    minimumStockLevel, reorderPoint, product.ReorderQuantity, product.UnitCost, isActive, "integration-test");
            }
            await using var context = CreateSmartInventoryDbContext(tenantId: tenantId);
            context.Products.Add(product);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            return product;
        }

        protected async Task<Warehouse> AddWarehouseAsync(string code, Guid? tenantId = null)
        {
            var warehouse = Warehouse.Create(code, $"{code} name",
                new Address { Street = "1 Test Street", City = "Test City", Country = "Test Country" },
                WarehouseType.Main, 100, "Manager", "manager@example.com", "555-0100", "integration-test");
            await using var context = CreateSmartInventoryDbContext(tenantId: tenantId);
            context.Warehouses.Add(warehouse);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            return warehouse;
        }

        /// <summary>Adds the stock of a product in a warehouse, in the tenant of the product.</summary>
        protected async Task<Stock> AddStockAsync(Product product, Warehouse warehouse, decimal onHand, decimal reserved = 0)
        {
            var stock = new Stock
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                WarehouseId = warehouse.Id,
                QuantityOnHand = onHand,
                QuantityReserved = reserved,
                QuantityAvailable = onHand - reserved,
                LastUpdatedAt = DateTime.UtcNow
            };
            await using var context = CreateSmartInventoryDbContext(tenantId: product.TenantId);
            context.Stocks.Add(stock);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            return stock;
        }
    }
}
