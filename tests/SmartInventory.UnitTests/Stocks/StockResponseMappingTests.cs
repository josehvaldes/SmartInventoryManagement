using FluentAssertions;
using Mapster;
using SmartInventory.API.Extensions;
using SmartInventory.Application.Common.Models;
using SmartInventory.Application.Features.Stocks.DTO;
using SmartInventory.Contracts.Responses.Stocks;
using SmartInventory.Domain.Enums;
using Xunit;

namespace SmartInventory.UnitTests.Stocks
{
    public class StockResponseMappingTests
    {
        [Fact]
        public void Should_KeepTheTotalsTheRowsAndTheNameOfTheUnit_When_ProductStockIsMapped()
        {
            var dto = new ProductStockDto
            {
                ProductId = Guid.NewGuid(),
                SKU = "SKU-1",
                ProductName = "Hammer",
                UnitOfMeasure = UnitOfMeasure.Box,
                TotalOnHand = 10,
                TotalReserved = 4,
                TotalAvailable = 6,
                Warehouses = [new() { WarehouseId = Guid.NewGuid(), WarehouseCode = "WH-1", WarehouseName = "Main", QuantityOnHand = 10, QuantityReserved = 4, QuantityAvailable = 6 }]
            };

            var response = dto.Adapt<ProductStockResponse>();

            response.UnitOfMeasure.Should().Be("Box");
            response.Should().BeEquivalentTo(dto, options => options.Excluding(stock => stock.UnitOfMeasure));
        }

        [Fact]
        public void Should_KeepThePagingAndTheItems_When_APageIsMapped()
        {
            var item = new LowStockDto
            {
                ProductId = Guid.NewGuid(),
                SKU = "SKU-1",
                ProductName = "Hammer",
                UnitOfMeasure = UnitOfMeasure.Box,
                QuantityAvailable = 1,
                MinimumStockLevel = 2,
                ReorderPoint = 3,
                ReorderQuantity = 4,
                IsBelowMinimum = true
            };

            var response = new PagedResult<LowStockDto>([item], TotalCount: 5, PageNumber: 2, PageSize: 1)
                .ToPagedResponse<LowStockDto, LowStockResponse>();

            response.TotalCount.Should().Be(5);
            response.PageNumber.Should().Be(2);
            response.TotalPages.Should().Be(5);
            response.HasPreviousPage.Should().BeTrue();
            response.HasNextPage.Should().BeTrue();
            var mapped = response.Items.Should().ContainSingle().Which;
            mapped.UnitOfMeasure.Should().Be("Box");
            mapped.Should().BeEquivalentTo(item, options => options.Excluding(low => low.UnitOfMeasure));
        }
    }
}
