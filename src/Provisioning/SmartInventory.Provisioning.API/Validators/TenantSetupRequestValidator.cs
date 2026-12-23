using FluentValidation;
using SmartInventory.Provisioning.Application.Common.Security;
using SmartInventory.Provisioning.Contracts.Requests;

namespace SmartInventory.Provisioning.API.Validators
{
    public sealed class TenantSetupRequestValidator : AbstractValidator<TenantSetupRequest>
    {
        public TenantSetupRequestValidator()
        {
            RuleFor(x => x.Code).NotEmpty().WithMessage("Code is required.");

            RuleFor(x => x.OwnerName).NotEmpty().WithMessage("Owner Name is required.")
                .MinimumLength(3).WithMessage("Owner Name must be at least 3 characters long.")
                .MaximumLength(100).WithMessage("Owner Name cannot exceed 100 characters.");    

            RuleFor(x => x.TenantUsername).NotEmpty().WithMessage("Tenant Username is required.")
                .MinimumLength(3).WithMessage("Tenant Username must be at least 3 characters long.")
                .MaximumLength(100).WithMessage("Tenant Username cannot exceed 100 characters.")
                .Matches(@"^[a-zA-Z0-9._-]+$").WithMessage("Only letters, numbers, '.', '-', and '_' are allowed.");
        
            RuleFor(x => x.Password).Password(); // Use the custom password validation rule

            RuleFor(x => x.ConfirmPassword)
                .NotEmpty().WithMessage("Confirm Password is required.")
                .Equal(x => x.Password).WithMessage("Passwords do not match.");

        }
    }
}
