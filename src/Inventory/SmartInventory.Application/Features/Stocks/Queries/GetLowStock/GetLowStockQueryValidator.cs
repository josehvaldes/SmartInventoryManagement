using FluentValidation;
using SmartInventory.Application.Common.Paging;

namespace SmartInventory.Application.Features.Stocks.Queries.GetLowStock
{
    public class GetLowStockQueryValidator : AbstractValidator<GetLowStockQuery>
    {
        public GetLowStockQueryValidator()
        {
            RuleFor(x => x.PageNumber).PageNumber();
            RuleFor(x => x.PageSize).PageSize();
        }
    }
}
