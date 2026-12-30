using FluentValidation;
using SmartInventory.Application.Common.Paging;

namespace SmartInventory.Application.Features.Warehouses.Queries.GetAllWarehouses
{
    public class GetAllWarehousesQueryValidator : AbstractValidator<GetAllWarehousesQuery>
    {
        public GetAllWarehousesQueryValidator()
        {
            RuleFor(x => x.PageNumber).PageNumber();
            RuleFor(x => x.PageSize).PageSize();
        }
    }
}
