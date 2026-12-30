using FluentValidation;
using SmartInventory.Application.Common.Paging;
using SmartInventory.Contracts.Requests;

namespace SmartInventory.API.Validators
{
    public class GetPagingRequestValidator : AbstractValidator<GetPagingRequest>
    {
        public GetPagingRequestValidator()
        {
            RuleFor(x => x.PageNumber).PageNumber();
            RuleFor(x => x.PageSize).PageSize();
        }
    }
}
