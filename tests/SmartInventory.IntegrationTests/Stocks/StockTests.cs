using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Contracts.Requests.Stocks;
using SmartInventory.Contracts.Responses;
using SmartInventory.Contracts.Responses.Stocks;
using SmartInventory.Domain.Enums;
using SmartInventory.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace SmartInventory.IntegrationTests.Stocks
{
    [Collection("Integration")]
    public class StockTests(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {
        private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, Guid userId, TenantRole role, object? body = null, string? slug = null, Guid? tenantId = null)
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.Authorization = new("Bearer", TestAuthHandler.UserToken(userId, role, tenantId));
            request.Headers.Add("X-Tenant-Slug", slug?? "legacy-tenant");
            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }
            return await Client.SendAsync(request, TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task Should_StockUpdated_When_StockReduced()
        {
            var managerId = (await AddUserAsync(TenantRole.Manager)).Id;

            var product = await AddProductAsync("ROLE-EXISTING");
            var warehouse1 = await AddWarehouseAsync("WH-1");
            var warehouse2 = await AddWarehouseAsync("WH-2");
            var stock1 = await AddStockAsync(product, warehouse1, onHand: 20, reserved: 5);
            var stock2 = await AddStockAsync(product, warehouse2, onHand: 15, reserved: 3);

            using var response = await SendAsync(HttpMethod.Get, $"/api/v1/products/{product.Id}/stock", managerId, TenantRole.Manager);
            var initialProductResponse = await response.Content.ReadFromJsonAsync<ProductStockResponse>(cancellationToken: TestContext.Current.CancellationToken);
            initialProductResponse.Should().NotBeNull();

            var endpoint = "/api/v1/stocks/reduction";
            int reductionQuantity = 10;
            var request = new RemoveStockRequest(product.Id, warehouse1.Id, reductionQuantity);

            var responseReduction = await SendAsync(HttpMethod.Post, endpoint, managerId, TenantRole.Manager, request);
            responseReduction.StatusCode.Should().Be(HttpStatusCode.NoContent);

            using var responseAfterReduction = await SendAsync(HttpMethod.Get, $"/api/v1/products/{product.Id}/stock", managerId, TenantRole.Manager);
            var afterReductionProductResponse = await responseAfterReduction.Content.ReadFromJsonAsync<ProductStockResponse>(cancellationToken: TestContext.Current.CancellationToken);
            
            afterReductionProductResponse.Should().NotBeNull();
            afterReductionProductResponse.TotalOnHand.Should().Be(initialProductResponse.TotalOnHand - reductionQuantity);
            afterReductionProductResponse.TotalAvailable.Should().Be(initialProductResponse.TotalAvailable - reductionQuantity);
        }

        [Fact]
        public async Task Should_StockNotVisible_When_UserFromDifferentTenant()
        {
            // Both products are low: they have less available than their reorder point.
            var tenant1 = await AddTenantAsync();
            var tenant2 = await AddTenantAsync();

            var productTenant1 = await AddProductAsync("TENANT1-PRODUCT", reorderPoint: 20, tenantId: tenant1.Id);
            var warehouseTenant1 = await AddWarehouseAsync("TENANT1-WH", tenantId: tenant1.Id);
            await AddStockAsync(productTenant1, warehouseTenant1, onHand: 20, reserved: 5);

            var productTenant2 = await AddProductAsync("TENANT2-PRODUCT", reorderPoint: 20, tenantId: tenant2.Id);
            var warehouseTenant2 = await AddWarehouseAsync("TENANT2-WH", tenantId: tenant2.Id);
            await AddStockAsync(productTenant2, warehouseTenant2, onHand: 15, reserved: 3);

            var userTenant1 = await AddUserAsync(TenantRole.Manager, tenantId: tenant1.Id);

            // Stock of a product
            using var responseTenant1 = await SendAsync(HttpMethod.Get, $"/api/v1/products/{productTenant1.Id}/stock", userTenant1.Id, TenantRole.Manager, slug: tenant1.Slug, tenantId: tenant1.Id);
            responseTenant1.StatusCode.Should().Be(HttpStatusCode.OK);
            var productStockTenant1 = await responseTenant1.Content.ReadFromJsonAsync<ProductStockResponse>(cancellationToken: TestContext.Current.CancellationToken);
            productStockTenant1.Should().NotBeNull();
            productStockTenant1.ProductId.Should().Be(productTenant1.Id);

            using var responseTenant2 = await SendAsync(HttpMethod.Get, $"/api/v1/products/{productTenant2.Id}/stock", userTenant1.Id, TenantRole.Manager, slug: tenant1.Slug, tenantId: tenant1.Id);
            responseTenant2.StatusCode.Should().Be(HttpStatusCode.NotFound);

            // Stock of a warehouse
            using var warehouseResponseTenant1 = await SendAsync(HttpMethod.Get, $"/api/v1/warehouses/{warehouseTenant1.Id}/stock", userTenant1.Id, TenantRole.Manager, slug: tenant1.Slug, tenantId: tenant1.Id);
            warehouseResponseTenant1.StatusCode.Should().Be(HttpStatusCode.OK);
            var warehouseStockTenant1 = await warehouseResponseTenant1.Content.ReadFromJsonAsync<PagedResponse<WarehouseStockResponse>>(cancellationToken: TestContext.Current.CancellationToken);
            warehouseStockTenant1.Should().NotBeNull();
            warehouseStockTenant1.TotalCount.Should().Be(1);
            warehouseStockTenant1.Items.Select(p => p.ProductId).Should().Equal(productTenant1.Id);

            using var warehouseResponseTenant2 = await SendAsync(HttpMethod.Get, $"/api/v1/warehouses/{warehouseTenant2.Id}/stock", userTenant1.Id, TenantRole.Manager, slug: tenant1.Slug, tenantId: tenant1.Id);
            warehouseResponseTenant2.StatusCode.Should().Be(HttpStatusCode.NotFound);

            // Low stock list
            using var lowStockResponse = await SendAsync(HttpMethod.Get, "/api/v1/stocks/low", userTenant1.Id, TenantRole.Manager, slug: tenant1.Slug, tenantId: tenant1.Id);
            lowStockResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var lowStock = await lowStockResponse.Content.ReadFromJsonAsync<PagedResponse<LowStockResponse>>(cancellationToken: TestContext.Current.CancellationToken);
            lowStock.Should().NotBeNull();
            lowStock.TotalCount.Should().Be(1);
            lowStock.Items.Select(p => p.ProductId).Should().Equal(productTenant1.Id);
        }

        [Fact]
        public async Task Should_ReturnWarehouseStockPageOrderedBySku_When_StockIsReadFromSqlServer()
        {
            var west = await AddWarehouseAsync("WH-WEST");
            var east = await AddWarehouseAsync("WH-EAST");
            var productC = await AddProductAsync("SKU-C");
            var productA = await AddProductAsync("SKU-A");
            var productB = await AddProductAsync("SKU-B");
            await AddStockAsync(productC, west, onHand: 30, reserved: 4);
            await AddStockAsync(productA, west, onHand: 10);
            await AddStockAsync(productB, west, onHand: 20);
            await AddStockAsync(productA, east, onHand: 99);                  // Another warehouse

            var firstPage = await Client.GetFromJsonAsync<PagedResponse<WarehouseStockResponse>>(
                $"/api/v1/warehouses/{west.Id}/stock?pageNumber=1&pageSize=2", TestContext.Current.CancellationToken);
            var secondPage = await Client.GetFromJsonAsync<PagedResponse<WarehouseStockResponse>>(
                $"/api/v1/warehouses/{west.Id}/stock?pageNumber=2&pageSize=2", TestContext.Current.CancellationToken);

            firstPage!.TotalCount.Should().Be(3);
            firstPage.Items.Select(p => p.SKU).Should().Equal("SKU-A", "SKU-B");
            firstPage.Items.Select(p => p.QuantityOnHand).Should().Equal(10, 20);
            secondPage!.TotalCount.Should().Be(3);
            secondPage.Items.Select(p => p.SKU).Should().Equal("SKU-C");
            secondPage.Items.Single().QuantityAvailable.Should().Be(26);
        }

        [Fact]
        public async Task Should_ReturnLowProductsByShortage_When_StockIsReadFromSqlServer()
        {
            var west = await AddWarehouseAsync("WH-WEST");
            var east = await AddWarehouseAsync("WH-EAST");

            // In the list
            await AddProductAsync("NO-STOCK", minimumStockLevel: 1, reorderPoint: 8);
            var below = await AddProductAsync("BELOW", minimumStockLevel: 5, reorderPoint: 10);
            await AddStockAsync(below, west, onHand: 20, reserved: 16);       // 4 available
            var splitBelow = await AddProductAsync("SPLIT-BELOW", minimumStockLevel: 2, reorderPoint: 10);
            await AddStockAsync(splitBelow, west, onHand: 3);
            await AddStockAsync(splitBelow, east, onHand: 1);                 // 4 in total
            var at = await AddProductAsync("AT", minimumStockLevel: 10, reorderPoint: 10);
            await AddStockAsync(at, west, onHand: 10);

            // Not in the list
            var splitAbove = await AddProductAsync("SPLIT-ABOVE", minimumStockLevel: 0, reorderPoint: 10);
            await AddStockAsync(splitAbove, west, onHand: 6);
            await AddStockAsync(splitAbove, east, onHand: 6);                 // 12 in total
            await AddProductAsync("INACTIVE", minimumStockLevel: 0, reorderPoint: 10, isActive: false);
            await AddProductAsync("NO-POINT", minimumStockLevel: 0, reorderPoint: 0);

            var page = await Client.GetFromJsonAsync<PagedResponse<LowStockResponse>>(
                "/api/v1/stocks/low", TestContext.Current.CancellationToken);

            page!.TotalCount.Should().Be(4);
            page.Items.Select(p => p.SKU).Should().Equal("NO-STOCK", "BELOW", "SPLIT-BELOW", "AT");
            page.Items.Select(p => p.QuantityAvailable).Should().Equal(0, 4, 4, 10);
            page.Items.Select(p => p.IsBelowMinimum).Should().Equal(true, true, false, false);
        }
    }
}

