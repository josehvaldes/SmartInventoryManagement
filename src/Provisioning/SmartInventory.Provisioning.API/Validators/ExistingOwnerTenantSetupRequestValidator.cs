using FluentValidation;
using SmartInventory.Provisioning.Contracts.Requests;

namespace SmartInventory.Provisioning.API.Validators
{
    public sealed class ExistingOwnerTenantSetupRequestValidator : AbstractValidator<ExistingOwnerTenantSetupRequest>
    {
        public ExistingOwnerTenantSetupRequestValidator()
        {
            RuleFor(x => x.Code).NotEmpty().WithMessage("Code is required.");

            // Not the rules for new passwords: an existing password may be older than them.
            RuleFor(x => x.Password).NotEmpty().WithMessage("Password is required.");
        }
    }
}
