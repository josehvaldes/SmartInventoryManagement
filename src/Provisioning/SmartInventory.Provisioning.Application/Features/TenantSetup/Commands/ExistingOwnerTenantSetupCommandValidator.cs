using FluentValidation;

namespace SmartInventory.Provisioning.Application.Features.TenantSetup.Commands
{
    public class ExistingOwnerTenantSetupCommandValidator : AbstractValidator<ExistingOwnerTenantSetupCommand>
    {
        public ExistingOwnerTenantSetupCommandValidator()
        {
            RuleFor(x => x.Code).NotEmpty().WithMessage("Code is required.");

            // Not the rules for new passwords: an existing password may be older than them.
            RuleFor(x => x.Password).NotEmpty().WithMessage("Password is required.");
        }
    }
}
