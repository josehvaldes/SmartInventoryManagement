using FluentAssertions;
using SmartInventory.Application.Common.Exceptions;
using SmartInventory.Application.Common.Models;
using SmartInventory.Application.Features.Stocks.DTO;
using SmartInventory.Application.Features.Stocks.Queries.GetWarehouseStock;
using SmartInventory.Domain.Enums;
using Xunit;

namespace SmartInventory.UnitTests.Stocks
{
    public class GetWarehouseStockQueryHandlerTests
    {
        private readonly StockTestData _data = new();

        [Fact]
        public async Task Should_ReturnItsProductsBySku_When_WarehouseHasStock()
        {
            var warehouse = _data.AddWarehouse("WH-1");
            var other = _data.AddWarehouse("WH-2");
            var second = _data.AddProduct("SKU-2");
            var first = _data.AddProduct("SKU-1");
            _data.AddStock(second, warehouse, onHand: 7);
            _data.AddStock(first, warehouse, onHand: 10, reserved: 4);
            _data.AddStock(first, other, onHand: 100);
            _data.AddStock(_data.AddProduct("SKU-3"), other, onHand: 100);

            var result = await Handle(warehouse.Id);

            result.TotalCount.Should().Be(2);
            result.Items.Should().BeEquivalentTo(
            [
                new WarehouseStockDto { ProductId = first.Id, SKU = "SKU-1", ProductName = "SKU-1 name", UnitOfMeasure = UnitOfMeasure.Box, QuantityOnHand = 10, QuantityReserved = 4, QuantityAvailable = 6 },
                new WarehouseStockDto { ProductId = second.Id, SKU = "SKU-2", ProductName = "SKU-2 name", UnitOfMeasure = UnitOfMeasure.Box, QuantityOnHand = 7, QuantityReserved = 0, QuantityAvailable = 7 }
            ], options => options.WithStrictOrdering());
        }

        [Fact]
        public async Task Should_ReturnThatPageAndTheFullCount_When_PageIsSmallerThanTheResult()
        {
            var warehouse = _data.AddWarehouse("WH-1");
            foreach (var sku in new[] { "SKU-3", "SKU-1", "SKU-2" })
                _data.AddStock(_data.AddProduct(sku), warehouse, onHand: 1);

            var result = await Handle(warehouse.Id, pageNumber: 2, pageSize: 2);

            result.Items.Select(item => item.SKU).Should().Equal("SKU-3");
            result.TotalCount.Should().Be(3);
        }

        [Fact]
        public async Task Should_ReturnAnEmptyPage_When_WarehouseHasNoStock()
        {
            var result = await Handle(_data.AddWarehouse("WH-1").Id);

            result.Items.Should().BeEmpty();
            result.TotalCount.Should().Be(0);
        }

        [Fact]
        public async Task Should_ThrowNotFound_When_WarehouseIsUnknown()
        {
            _data.AddWarehouse("WH-1");

            var act = () => Handle(Guid.NewGuid());

            await act.Should().ThrowAsync<EntityNotFoundException>().WithMessage("*Warehouse*");
        }

        private Task<PagedResult<WarehouseStockDto>> Handle(Guid warehouseId, int pageNumber = 1, int pageSize = 20) =>
            new GetWarehouseStockQueryHandler(_data.CreateDbContext())
                .Handle(new GetWarehouseStockQuery(warehouseId, pageNumber, pageSize), TestContext.Current.CancellationToken);
    }
}
