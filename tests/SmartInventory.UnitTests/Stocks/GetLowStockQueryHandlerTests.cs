using FluentAssertions;
using SmartInventory.Application.Common.Models;
using SmartInventory.Application.Features.Stocks.DTO;
using SmartInventory.Application.Features.Stocks.Queries.GetLowStock;
using SmartInventory.Domain.Enums;
using Xunit;

namespace SmartInventory.UnitTests.Stocks
{
    public class GetLowStockQueryHandlerTests
    {
        private readonly StockTestData _data = new();

        public GetLowStockQueryHandlerTests()
        {
            var west = _data.AddWarehouse("WH-WEST");
            var east = _data.AddWarehouse("WH-EAST");

            _data.AddStock(_data.AddProduct("ABOVE", reorderPoint: 10), west, onHand: 11);
            _data.AddStock(_data.AddProduct("AT", minimumStockLevel: 10, reorderPoint: 10), west, onHand: 10);
            // On hand is above the reorder point, but most of it is reserved.
            _data.AddStock(_data.AddProduct("BELOW", minimumStockLevel: 5, reorderPoint: 10), west, onHand: 20, reserved: 16);

            // Each warehouse is below the reorder point, but together they are above it.
            var splitAbove = _data.AddProduct("SPLIT-ABOVE", reorderPoint: 10);
            _data.AddStock(splitAbove, west, onHand: 6);
            _data.AddStock(splitAbove, east, onHand: 6);
            var splitBelow = _data.AddProduct("SPLIT-BELOW", minimumStockLevel: 2, reorderPoint: 10);
            _data.AddStock(splitBelow, west, onHand: 3);
            _data.AddStock(splitBelow, east, onHand: 1);

            _data.AddProduct("NO-STOCK", minimumStockLevel: 1, reorderPoint: 8);
            _data.AddProduct("INACTIVE", reorderPoint: 10, isActive: false);
            _data.AddProduct("NO-REORDER-POINT", reorderPoint: 0);
        }

        [Fact]
        public async Task Should_ReturnTheActiveProductsAtOrBelowTheirPointByShortage_When_StockIsLow()
        {
            var result = await Handle();

            // Shortages: 8, 6, 6 and 0. BELOW and SPLIT-BELOW are equal, so they follow the SKU.
            result.Items.Select(item => (item.SKU, item.QuantityAvailable, item.IsBelowMinimum)).Should().Equal(
                ("NO-STOCK", 0m, true),
                ("BELOW", 4m, true),
                ("SPLIT-BELOW", 4m, false),
                ("AT", 10m, false));
            result.TotalCount.Should().Be(4);
        }

        [Fact]
        public async Task Should_ReturnTheDataNeededToReorder_When_ProductIsLow()
        {
            var item = (await Handle()).Items[0];

            item.ProductId.Should().NotBeEmpty();
            item.ProductName.Should().Be("NO-STOCK name");
            item.UnitOfMeasure.Should().Be(UnitOfMeasure.Box);
            item.MinimumStockLevel.Should().Be(1);
            item.ReorderPoint.Should().Be(8);
            item.ReorderQuantity.Should().Be(50);
        }

        [Fact]
        public async Task Should_ReturnThatPageAndTheFullCount_When_PageIsSmallerThanTheResult()
        {
            var result = await Handle(pageNumber: 2, pageSize: 3);

            result.Items.Select(item => item.SKU).Should().Equal("AT");
            result.TotalCount.Should().Be(4);
        }

        private Task<PagedResult<LowStockDto>> Handle(int pageNumber = 1, int pageSize = 20) =>
            new GetLowStockQueryHandler(_data.CreateDbContext())
                .Handle(new GetLowStockQuery(pageNumber, pageSize), TestContext.Current.CancellationToken);
    }
}
