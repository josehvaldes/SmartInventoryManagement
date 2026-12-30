using FluentValidation;
using SmartInventory.Application.Common.Paging;

namespace SmartInventory.Application.Features.Products.Queries.GetAllProducts
{
    public class GetAllProductsQueryValidator : AbstractValidator<GetAllProductsQuery>
    {
        public const int SearchMaxLength = 100;

        public GetAllProductsQueryValidator()
        {
            RuleFor(x => x.PageNumber).PageNumber();
            RuleFor(x => x.PageSize).PageSize();
            RuleFor(x => x.Search)
                .MaximumLength(SearchMaxLength).WithMessage($"Search cannot exceed {SearchMaxLength} characters.");
            RuleFor(x => x.Category)
                .IsInEnum().WithMessage("Category is not valid.");
        }
    }
}
