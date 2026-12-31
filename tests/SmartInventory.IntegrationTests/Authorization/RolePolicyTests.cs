using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Contracts.Requests.Products;
using SmartInventory.Contracts.Requests.Stocks;
using SmartInventory.Domain.Enums;
using SmartInventory.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;


namespace SmartInventory.IntegrationTests.Authorization
{
    [Collection("Integration")]
    public class RolePolicyTests(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {
        private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, Guid userId, TenantRole role, object? body = null)
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.Authorization = new("Bearer", TestAuthHandler.UserToken(userId, role));
            request.Headers.Add("X-Tenant-Slug", "legacy-tenant");
            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }
            return await Client.SendAsync(request, TestContext.Current.CancellationToken);
        }

        private static CreateProductRequest NewProduct(string sku) => new()
        {
            SKU = sku,
            Name = "Role Policy Product",
            Description = "Product for role policy tests",
            Category = ProductCategory.Electronics.ToString(),
            UnitOfMeasure = UnitOfMeasure.Piece.ToString(),
            MinimumStockLevel = 5,
            ReorderPoint = 8,
            ReorderQuantity = 20,
            UnitCost = 9.99m
        };

        private async Task AssertCanReadProductsAsync(Guid userId, TenantRole role)
        {
            using var response = await SendAsync(HttpMethod.Get, "/api/v1/products", userId, role);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Feature 0008, S3.
        [Fact]
        public async Task Should_RejectProductCreationWithoutAddingProduct_When_UserIsMember()
        {
            var memberId = (await AddUserAsync(TenantRole.Member)).Id;
            await AssertCanReadProductsAsync(memberId, TenantRole.Member);
            var newProduct = NewProduct("ROLE-NEW");

            using var response = await SendAsync(HttpMethod.Post, "/api/v1/products", memberId, TenantRole.Member, newProduct);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            await using var verification = CreateSmartInventoryDbContext();
            (await verification.Products.CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
        }

        [Fact]
        public async Task Should_RejectStockReductionWithoutChangingStock_When_UserIsMember()
        {
            var memberId = (await AddUserAsync(TenantRole.Member)).Id;
            var product = await AddProductAsync("ROLE-EXISTING");
            var warehouse = await AddWarehouseAsync("ROLE-WH");
            var stock = await AddStockAsync(product, warehouse, onHand: 20, reserved: 5);
            await AssertCanReadProductsAsync(memberId, TenantRole.Member);

            using var response = await SendAsync(HttpMethod.Post, "/api/v1/stocks/reduction", memberId, TenantRole.Member,
                new RemoveStockRequest(product.Id, warehouse.Id, 1));

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            await using var verification = CreateSmartInventoryDbContext();
            var unchangedStock = await verification.Stocks.SingleAsync(s => s.Id == stock.Id, TestContext.Current.CancellationToken);
            unchangedStock.QuantityOnHand.Should().Be(20);
            unchangedStock.QuantityReserved.Should().Be(5);
            unchangedStock.QuantityAvailable.Should().Be(15);
        }

        [Fact]
        public async Task Should_RejectProductDeletionWithoutRemovingProduct_When_UserIsMember()
        {
            var memberId = (await AddUserAsync(TenantRole.Member)).Id;
            var product = await AddProductAsync("ROLE-EXISTING");
            await AssertCanReadProductsAsync(memberId, TenantRole.Member);

            using var response = await SendAsync(HttpMethod.Delete, $"/api/v1/products/{product.Id}", memberId, TenantRole.Member);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            await using var verification = CreateSmartInventoryDbContext();
            (await verification.Products.AnyAsync(p => p.Id == product.Id, TestContext.Current.CancellationToken)).Should().BeTrue();
        }

        // Feature 0008, S4.
        [Fact]
        public async Task Should_CreateProduct_When_UserIsManager()
        {
            var managerId = (await AddUserAsync(TenantRole.Manager)).Id;
            var newProduct = NewProduct("ROLE-MANAGER");
            using var response = await SendAsync(HttpMethod.Post, "/api/v1/products", managerId, TenantRole.Manager, newProduct);

            response.StatusCode.Should().Be(HttpStatusCode.Created);
            using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: TestContext.Current.CancellationToken);
            document.Should().NotBeNull();
            var productId = document!.RootElement.GetProperty("id").GetGuid();
            productId.Should().NotBeEmpty();
            await using var verification = CreateSmartInventoryDbContext();
            var product = await verification.Products.SingleAsync(p => p.Id == productId, TestContext.Current.CancellationToken);
            product.SKU.Should().Be(newProduct.SKU);
        }

        [Fact]
        public async Task Should_RejectProductDeletionWithoutRemovingProduct_When_UserIsManager()
        {
            var managerId = (await AddUserAsync(TenantRole.Manager)).Id;
            var newProduct = NewProduct("ROLE-MANAGER");
            using var create = await SendAsync(HttpMethod.Post, "/api/v1/products", managerId, TenantRole.Manager, newProduct);
            create.StatusCode.Should().Be(HttpStatusCode.Created);
            using var document = await create.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: TestContext.Current.CancellationToken);
            document.Should().NotBeNull();
            var productId = document!.RootElement.GetProperty("id").GetGuid();
            productId.Should().NotBeEmpty();

            using var response = await SendAsync(HttpMethod.Delete, $"/api/v1/products/{productId}", managerId, TenantRole.Manager);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            await using var verification = CreateSmartInventoryDbContext();
            var product = await verification.Products.SingleAsync(p => p.Id == productId, TestContext.Current.CancellationToken);
            product.SKU.Should().Be(newProduct.SKU);
        }
    }
}
