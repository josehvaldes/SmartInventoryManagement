using FluentValidation;
using SmartInventory.Domain.Enums;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.UpdateTenantRequestStatus
{
    public class UpdateTenantRequestStatusCommandValidator : AbstractValidator<UpdateTenantRequestStatusCommand>
    {
        public const int ReasonMaxLength = 500;

        // The only statuses an administrator may set.
        public static readonly TenantRequestStatus[] AdminStatuses = [TenantRequestStatus.Invited, TenantRequestStatus.Rejected];

        public UpdateTenantRequestStatusCommandValidator()
        {
            RuleFor(x => x.Id)
                .NotEmpty().WithMessage("Tenant request id is required.");

            RuleFor(x => x.Status)
                .Must(status => AdminStatuses.Contains(status))
                .WithMessage("Status must be Invited or Rejected.");

            RuleFor(x => x.Reason)
                .NotEmpty().When(x => x.Status == TenantRequestStatus.Rejected)
                .WithMessage("A reason is required to reject a tenant request.");

            RuleFor(x => x.Reason)
                .MaximumLength(ReasonMaxLength).WithMessage($"Reason cannot exceed {ReasonMaxLength} characters.");
        }
    }
}
