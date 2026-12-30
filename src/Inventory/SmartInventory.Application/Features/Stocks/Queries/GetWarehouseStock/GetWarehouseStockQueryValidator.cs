using FluentValidation;
using SmartInventory.Application.Common.Paging;

namespace SmartInventory.Application.Features.Stocks.Queries.GetWarehouseStock
{
    public class GetWarehouseStockQueryValidator : AbstractValidator<GetWarehouseStockQuery>
    {
        public GetWarehouseStockQueryValidator()
        {
            RuleFor(x => x.PageNumber).PageNumber();
            RuleFor(x => x.PageSize).PageSize();
        }
    }
}
