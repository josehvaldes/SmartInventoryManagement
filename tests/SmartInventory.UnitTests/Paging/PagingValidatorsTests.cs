using FluentAssertions;
using FluentValidation.Results;
using SmartInventory.API.Validators;
using SmartInventory.Application.Features.Products.Queries.GetAllProducts;
using SmartInventory.Application.Features.Stocks.Queries.GetLowStock;
using SmartInventory.Application.Features.Stocks.Queries.GetWarehouseStock;
using SmartInventory.Application.Features.Warehouses.Queries.GetAllWarehouses;
using SmartInventory.Contracts.Requests;
using SmartInventory.Contracts.Requests.Products;
using SmartInventory.Domain.Enums;
using Xunit;

namespace SmartInventory.UnitTests.Paging
{
    public class PagingValidatorsTests
    {
        // Every validator of a paged endpoint, so all of them have the same limits.
        private static readonly Dictionary<string, Func<int, int, ValidationResult>> Validators = new()
        {
            ["paging request"] = (number, size) => new GetPagingRequestValidator().Validate(new GetPagingRequest { PageNumber = number, PageSize = size }),
            ["products request"] = (number, size) => new GetProductsRequestValidator().Validate(new GetProductsRequest { PageNumber = number, PageSize = size }),
            ["products query"] = (number, size) => new GetAllProductsQueryValidator().Validate(new GetAllProductsQuery(number, size)),
            ["warehouses query"] = (number, size) => new GetAllWarehousesQueryValidator().Validate(new GetAllWarehousesQuery(number, size)),
            ["warehouse stock query"] = (number, size) => new GetWarehouseStockQueryValidator().Validate(new GetWarehouseStockQuery(Guid.NewGuid(), number, size)),
            ["low stock query"] = (number, size) => new GetLowStockQueryValidator().Validate(new GetLowStockQuery(number, size)),
        };

        public static TheoryData<string> ValidatorNames() => [.. Validators.Keys];

        [Theory]
        [MemberData(nameof(ValidatorNames))]
        public void Should_AcceptOnlyPagesFromOneAndSizesFromOneToOneHundred_When_PagingIsValidated(string validator)
        {
            var validate = Validators[validator];

            validate(1, 1).IsValid.Should().BeTrue();
            validate(1000, 100).IsValid.Should().BeTrue();
            AssertError(validate(0, 20), "PageNumber");
            AssertError(validate(-1, 20), "PageNumber");
            AssertError(validate(1, 0), "PageSize");
            AssertError(validate(1, -1), "PageSize");
            AssertError(validate(1, 101), "PageSize");
        }

        [Fact]
        public void Should_Pass_When_ProductsRequestHasOnlyDefaults()
        {
            var request = new GetProductsRequest();

            new GetProductsRequestValidator().Validate(request).IsValid.Should().BeTrue();
            request.PageNumber.Should().Be(1);
            request.PageSize.Should().Be(20);
        }

        [Fact]
        public void Should_AcceptAtMostOneHundredCharacters_When_SearchIsValidated()
        {
            var longest = new string('a', 100);
            var tooLong = new string('a', 101);

            ValidateRequest(search: longest).IsValid.Should().BeTrue();
            AssertError(ValidateRequest(search: tooLong), "Search");
            new GetAllProductsQueryValidator().Validate(new GetAllProductsQuery(1, 20, longest)).IsValid.Should().BeTrue();
            AssertError(new GetAllProductsQueryValidator().Validate(new GetAllProductsQuery(1, 20, tooLong)), "Search");
        }

        [Theory]
        [InlineData("Tools", true)]
        [InlineData("rawmaterials", true)]
        [InlineData("Unknown", false)]
        [InlineData("4", false)] // by name only
        public void Should_AcceptOnlyTheNameOfACategory_When_CategoryIsValidated(string category, bool isValid)
        {
            var result = ValidateRequest(category: category);

            result.IsValid.Should().Be(isValid);
            if (!isValid)
                AssertError(result, "Category");
        }

        [Fact]
        public void Should_Fail_When_QueryCategoryIsNotDefined()
        {
            AssertError(new GetAllProductsQueryValidator().Validate(new GetAllProductsQuery(1, 20, Category: (ProductCategory)50)), "Category");
        }

        private static ValidationResult ValidateRequest(string? search = null, string? category = null) =>
            new GetProductsRequestValidator().Validate(new GetProductsRequest { Search = search, Category = category });

        private static void AssertError(ValidationResult result, string property) =>
            result.Errors.Should().ContainSingle().Which.PropertyName.Should().Be(property);
    }
}
