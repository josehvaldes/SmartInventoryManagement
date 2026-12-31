using FluentAssertions;
using NSubstitute;
using SmartInventory.Application.Common.Cache;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Models;
using SmartInventory.Application.Features.Products.DTO;
using SmartInventory.Application.Features.Products.Queries.GetAllProducts;
using SmartInventory.Domain.Entities;
using SmartInventory.Domain.Enums;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.UnitTests.Products
{
    public class ProductSearchTests
    {
        // Not in the order of the SKU, on purpose.
        private readonly List<Product> _products =
        [
            CreateProduct("TOOL-002", "Cable cutter", ProductCategory.Tools),
            CreateProduct("ELEC-003", "Power strip", ProductCategory.Electronics),
            CreateProduct("ELEC-001", "USB cable", ProductCategory.Electronics),
            CreateProduct("TOOL-001", "Hammer", ProductCategory.Tools, isActive: false),
            CreateProduct("ELEC-002", "HDMI cable", ProductCategory.Electronics, isActive: false),
        ];

        [Theory]
        [InlineData(null, null, null, "ELEC-001,ELEC-002,ELEC-003,TOOL-001,TOOL-002")]
        [InlineData("  ", null, null, "ELEC-001,ELEC-002,ELEC-003,TOOL-001,TOOL-002")]
        [InlineData("LEC-00", null, null, "ELEC-001,ELEC-002,ELEC-003")]
        [InlineData("amme", null, null, "TOOL-001")]
        [InlineData("able", null, null, "ELEC-001,ELEC-002,TOOL-002")]
        [InlineData("nothing", null, null, "")]
        [InlineData(null, ProductCategory.Tools, null, "TOOL-001,TOOL-002")]
        [InlineData(null, null, true, "ELEC-001,ELEC-003,TOOL-002")]
        [InlineData(null, null, false, "ELEC-002,TOOL-001")]
        [InlineData("able", ProductCategory.Electronics, true, "ELEC-001")]
        public async Task Should_ReturnAndCountOnlyTheMatchingProducts_When_FiltersAreSet(
            string? search, ProductCategory? category, bool? isActive, string expectedSkus)
        {
            var expected = expectedSkus.Split(',', StringSplitOptions.RemoveEmptyEntries);

            var result = await Handle(new GetAllProductsQuery(1, 20, search, category, isActive));

            result.Items.Select(product => product.SKU).Should().Equal(expected);
            result.TotalCount.Should().Be(expected.Length);
        }

        [Fact]
        public async Task Should_CountEveryMatchingProduct_When_PageIsSmallerThanTheResult()
        {
            var result = await Handle(new GetAllProductsQuery(1, 1, Search: "able"));

            result.Items.Should().ContainSingle();
            result.TotalCount.Should().Be(3);
            result.HasNextPage.Should().BeTrue();
        }

        [Fact]
        public async Task Should_FollowTheSkuWithoutRepeatedOrMissingProducts_When_PagesAreConsecutive()
        {
            var first = await Handle(new GetAllProductsQuery(1, 3));
            var second = await Handle(new GetAllProductsQuery(2, 3));

            first.Items.Select(product => product.SKU).Should().Equal("ELEC-001", "ELEC-002", "ELEC-003");
            second.Items.Select(product => product.SKU).Should().Equal("TOOL-001", "TOOL-002");
        }

        [Fact]
        public async Task Should_ReturnAnEmptyPage_When_PageNumberIsTheLargestInteger()
        {
            var result = await Handle(new GetAllProductsQuery(int.MaxValue, 100));

            result.Items.Should().BeEmpty();
            result.TotalCount.Should().Be(5);
        }

        private Task<PagedResult<ProductDto>> Handle(GetAllProductsQuery query)
        {
            var db = Substitute.For<IApplicationDbContext>();
            var products = MockDbSetHelper.CreateMockDbSet(_products);
            db.Products.Returns(products);
            return new GetAllProductsQueryHandler(db, Substitute.For<ICacheKeyFactory>(), Substitute.For<ICacheService>())
                .Handle(query, TestContext.Current.CancellationToken);
        }

        private static Product CreateProduct(string sku, string name, ProductCategory category, bool isActive = true)
        {
            var product = Product.Create(sku, name, "description", category, UnitOfMeasure.Piece, 1, 2, 3, 4, "test");
            product.UpdateDetails(name, "description", category, UnitOfMeasure.Piece, 1, 2, 3, 4, isActive, "test");
            return product;
        }
    }
}
