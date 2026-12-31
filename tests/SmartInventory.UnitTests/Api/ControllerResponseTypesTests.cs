using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using SmartInventory.API.Controllers;
using SmartInventory.API.Controllers.V1;
using SmartInventory.Contracts.Responses;
using SmartInventory.Contracts.Responses.Auth;
using SmartInventory.Contracts.Responses.Products;
using SmartInventory.Contracts.Responses.Stocks;
using SmartInventory.Contracts.Responses.Users;
using SmartInventory.Contracts.Responses.Warehouses;
using Xunit;

namespace SmartInventory.UnitTests.Api
{
    public class ControllerResponseTypesTests
    {
        [Theory]
        [InlineData(typeof(VersionsController), nameof(VersionsController.Get), 200, typeof(IEnumerable<ApiVersionResponse>))]
        [InlineData(typeof(SessionsController), nameof(SessionsController.Session), 200, typeof(LoginResponse))]
        [InlineData(typeof(SessionsController), nameof(SessionsController.RefreshToken), 200, typeof(LoginResponse))]
        [InlineData(typeof(SessionsController), nameof(SessionsController.Revoke), 204, typeof(void))]
        [InlineData(typeof(UsersController), nameof(UsersController.RegisterUser), 201, typeof(TenantUserResponse))]
        [InlineData(typeof(ProductsController), nameof(ProductsController.CreateProduct), 201, typeof(CreatedResourceResponse))]
        [InlineData(typeof(ProductsController), nameof(ProductsController.UploadProductData), 200, typeof(ProductImageResponse))]
        [InlineData(typeof(ProductsController), nameof(ProductsController.GetUploadUrl), 200, typeof(ProductUploadUrlResponse))]
        [InlineData(typeof(ProductsController), nameof(ProductsController.DeleteProduct), 204, typeof(void))]
        [InlineData(typeof(ProductsController), nameof(ProductsController.GetAll), 200, typeof(PagedResponse<ProductResponse>))]
        [InlineData(typeof(ProductsController), nameof(ProductsController.GetProduct), 200, typeof(ProductResponse))]
        [InlineData(typeof(ProductsController), nameof(ProductsController.GetProductStock), 200, typeof(ProductStockResponse))]
        [InlineData(typeof(WarehousesController), nameof(WarehousesController.CreateWarehouse), 201, typeof(CreatedResourceResponse))]
        [InlineData(typeof(WarehousesController), nameof(WarehousesController.DeleteWarehouse), 204, typeof(void))]
        [InlineData(typeof(WarehousesController), nameof(WarehousesController.GetAll), 200, typeof(PagedResponse<WarehouseResponse>))]
        [InlineData(typeof(WarehousesController), nameof(WarehousesController.GetWarehouse), 200, typeof(WarehouseResponse))]
        [InlineData(typeof(WarehousesController), nameof(WarehousesController.GetWarehouseStock), 200, typeof(PagedResponse<WarehouseStockResponse>))]
        [InlineData(typeof(StocksController), nameof(StocksController.StockReduction), 204, typeof(void))]
        [InlineData(typeof(StocksController), nameof(StocksController.GetLowStock), 200, typeof(PagedResponse<LowStockResponse>))]
        public void Should_DeclareSuccessResponse_When_ControllerActionIsDocumented(Type controller, string action, int statusCode, Type responseType)
        {
            var responses = controller.GetMethod(action)!.GetCustomAttributes<ProducesResponseTypeAttribute>();

            responses.Should().ContainSingle(response => response.StatusCode == statusCode && response.Type == responseType);
        }

        [Fact]
        public void Should_PreserveJsonShape_When_AnonymousResponsesUseNamedContracts()
        {
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            var id = Guid.NewGuid();
            IReadOnlyList<Link> links = [new Link("/example", "self", "GET")];

            JsonSerializer.Serialize(new CreatedResourceResponse(id, links), options)
                .Should().Be(JsonSerializer.Serialize(new { Id = id, Links = links }, options));
            JsonSerializer.Serialize(new ProductImageResponse("image"), options)
                .Should().Be(JsonSerializer.Serialize(new { ImageUrl = "image" }, options));
            JsonSerializer.Serialize(new ProductUploadUrlResponse("upload"), options)
                .Should().Be(JsonSerializer.Serialize(new { UploadUrl = "upload" }, options));
            JsonSerializer.Serialize(new ApiVersionResponse("v1", false, null), options)
                .Should().Be(JsonSerializer.Serialize(new { version = "v1", isDeprecated = false, sunsetPolicy = (string?)null }, options));
        }
    }
}