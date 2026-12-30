using FluentAssertions;
using NSubstitute;
using SmartInventory.Application.Common.Cache;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Features.Warehouses.DTO;
using SmartInventory.Application.Features.Warehouses.Queries.GetAllWarehouses;
using SmartInventory.Domain.Entities;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.UnitTests.Warehouses
{
    public class GetAllWarehousesQueryHandlerTests
    {
        private readonly IApplicationDbContext _db;
        private readonly GetAllWarehousesQueryHandler _handler;
        private readonly ICacheService _cache;
        private readonly List<Warehouse> _warehouses;
        private readonly ICacheKeyFactory _cacheKeyFactory;
        public GetAllWarehousesQueryHandlerTests()
        {
            _warehouses = WarehouseLoader.LoadWarehouses();
            var mockWarehousesSet = MockDbSetHelper.CreateMockDbSet(_warehouses);
            _db = Substitute.For<IApplicationDbContext>();
            _db.Warehouses.Returns(mockWarehousesSet);

            _cache = Substitute.For<ICacheService>();
            _cache.GetAsync<List<WarehouseDto>>(Arg.Any<string>()).Returns((List<WarehouseDto>?)null); // Simulate cache miss
            _cacheKeyFactory = Substitute.For<ICacheKeyFactory>();
            _cacheKeyFactory.ById<WarehouseDto>(Arg.Any<Guid>()).Returns(callInfo => $"WarehouseDto:{callInfo.Arg<Guid>()}");

            _handler = new GetAllWarehousesQueryHandler(_db, _cacheKeyFactory, _cache);
        }

        [Fact]
        public async Task GetAllWarehousesQueryHandler_Returns_List_of_Warehouses()
        {
            // Arrange
            var query = new GetAllWarehousesQuery(PageNumber: 1, PageSize: 20);

            // Act
            var result = await _handler.Handle(query, CancellationToken.None);

            // Assert
            result.Should().NotBeNull();
            result.Items.Count.Should().Be(_warehouses.Count);
        }

        [Fact]
        public async Task Handle_Returns_Empty_List_When_No_Warehouses_Exist()
        {
            // Arrange
            var emptySet = MockDbSetHelper.CreateMockDbSet(new List<Warehouse>());
            _db.Warehouses.Returns(emptySet);
            var query = new GetAllWarehousesQuery(PageNumber: 1, PageSize: 20);

            // Act
            var result = await _handler.Handle(query, CancellationToken.None);

            // Assert
            result.Should().NotBeNull();
            result.Items.Should().BeEmpty();
        }

        [Fact]
        public async Task Should_FollowTheCodeWithoutRepeatedOrMissingWarehouses_When_PagesAreConsecutive()
        {
            var unordered = _warehouses.OrderByDescending(warehouse => warehouse.Code).ToList();
            var warehousesSet = MockDbSetHelper.CreateMockDbSet(unordered);
            _db.Warehouses.Returns(warehousesSet);

            var first = await _handler.Handle(new GetAllWarehousesQuery(1, 2), CancellationToken.None);
            var second = await _handler.Handle(new GetAllWarehousesQuery(2, 2), CancellationToken.None);

            first.Items.Concat(second.Items).Select(warehouse => warehouse.Code)
                .Should().Equal(_warehouses.Select(warehouse => warehouse.Code).Order().Take(4));
        }
    }
}
