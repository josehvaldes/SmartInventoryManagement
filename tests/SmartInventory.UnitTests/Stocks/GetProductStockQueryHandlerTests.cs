using FluentAssertions;
using SmartInventory.Application.Common.Exceptions;
using SmartInventory.Application.Features.Stocks.DTO;
using SmartInventory.Application.Features.Stocks.Queries.GetProductStock;
using SmartInventory.Domain.Enums;
using Xunit;

namespace SmartInventory.UnitTests.Stocks
{
    public class GetProductStockQueryHandlerTests
    {
        private readonly StockTestData _data = new();

        [Fact]
        public async Task Should_ReturnOneRowPerWarehouseAndTheTotals_When_ProductIsInTwoWarehouses()
        {
            var product = _data.AddProduct("SKU-1");
            var west = _data.AddWarehouse("WH-WEST");
            var east = _data.AddWarehouse("WH-EAST");
            _data.AddStock(product, west, onHand: 10, reserved: 4);
            _data.AddStock(product, east, onHand: 5.5m, reserved: 1);
            _data.AddStock(_data.AddProduct("SKU-2"), west, onHand: 100);

            var result = await Handle(product.Id);

            result.Should().BeEquivalentTo(new ProductStockDto
            {
                ProductId = product.Id,
                SKU = "SKU-1",
                ProductName = "SKU-1 name",
                UnitOfMeasure = UnitOfMeasure.Box,
                TotalOnHand = 15.5m,
                TotalReserved = 5,
                TotalAvailable = 10.5m,
                Warehouses =
                [
                    new() { WarehouseId = east.Id, WarehouseCode = "WH-EAST", WarehouseName = "WH-EAST name", QuantityOnHand = 5.5m, QuantityReserved = 1, QuantityAvailable = 4.5m },
                    new() { WarehouseId = west.Id, WarehouseCode = "WH-WEST", WarehouseName = "WH-WEST name", QuantityOnHand = 10, QuantityReserved = 4, QuantityAvailable = 6 }
                ]
            }, options => options.WithStrictOrdering());
        }

        [Fact]
        public async Task Should_ReturnZeroTotalsAndNoRows_When_ProductHasNoStock()
        {
            var product = _data.AddProduct("SKU-1");

            var result = await Handle(product.Id);

            result.SKU.Should().Be("SKU-1");
            result.TotalOnHand.Should().Be(0);
            result.TotalReserved.Should().Be(0);
            result.TotalAvailable.Should().Be(0);
            result.Warehouses.Should().BeEmpty();
        }

        [Fact]
        public async Task Should_ThrowNotFound_When_ProductIsUnknown()
        {
            _data.AddProduct("SKU-1");

            var act = () => Handle(Guid.NewGuid());

            await act.Should().ThrowAsync<EntityNotFoundException>().WithMessage("*Product*");
        }

        private Task<ProductStockDto> Handle(Guid productId) =>
            new GetProductStockQueryHandler(_data.CreateDbContext())
                .Handle(new GetProductStockQuery(productId), TestContext.Current.CancellationToken);
    }
}
