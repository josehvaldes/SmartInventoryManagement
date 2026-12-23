
using FluentValidation;
using SmartInventory.Provisioning.Application.Common.Security;

namespace SmartInventory.Provisioning.Application.Features.TenantSetup.Commands
{
    public class TenantSetupCommandValidator : AbstractValidator<TenantSetupCommand>
    {
        public TenantSetupCommandValidator()
        {
            RuleFor(x => x.Code).NotEmpty().WithMessage("Code is required.");
            RuleFor(x => x.OwnerName).NotEmpty().WithMessage("Owner Name is required.")
                .MinimumLength(3).WithMessage("Owner Name must be at least 3 characters long.")
                .MaximumLength(100).WithMessage("Owner Name cannot exceed 100 characters.");

            RuleFor(x => x.TenantUsername).NotEmpty().WithMessage("Tenant Username is required.")
                .MinimumLength(3).WithMessage("Tenant Username must be at least 3 characters long.")
                .MaximumLength(100).WithMessage("Tenant Username cannot exceed 100 characters.")
                .Matches(@"^[a-zA-Z0-9._-]+$").WithMessage("Only letters, numbers, '.', '-', and '_' are allowed.");

            RuleFor(x => x.Password).NotEmpty().WithMessage("Password is required.");
            RuleFor(x => x.Password).Password(); // Use the custom password validation rule
        }
    }
}
