using FluentValidation;
using SmartInventory.Application.Features.Products.Queries.GetAllProducts;
using SmartInventory.Contracts.Requests.Products;
using SmartInventory.Domain.Enums;

namespace SmartInventory.API.Validators
{
    public class GetProductsRequestValidator : AbstractValidator<GetProductsRequest>
    {
        public GetProductsRequestValidator()
        {
            Include(new GetPagingRequestValidator());

            RuleFor(x => x.Search)
                .MaximumLength(GetAllProductsQueryValidator.SearchMaxLength)
                .WithMessage($"Search cannot exceed {GetAllProductsQueryValidator.SearchMaxLength} characters.");

            RuleFor(x => x.Category)
                .IsEnumName(typeof(ProductCategory), caseSensitive: false)
                .WithMessage($"Category must be one of: {string.Join(", ", Enum.GetNames<ProductCategory>())}");
        }
    }
}
