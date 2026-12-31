using FluentValidation;
using SmartInventory.Provisioning.Contracts.Requests;

namespace SmartInventory.Provisioning.API.Validators
{
    public class CreateTenantRequestValidator : AbstractValidator<CreateTenantRequest>
    {
        public CreateTenantRequestValidator()
        {
            RuleFor(x => x.OwnerName)
                .NotEmpty().WithMessage("Owner name is required.")
                .MaximumLength(100).WithMessage("Owner name cannot exceed 100 characters.");
            RuleFor(x => x.OwnerEmail)
                .NotEmpty().WithMessage("Owner email is required.")
                .EmailAddress().WithMessage("Invalid email format.");
            RuleFor(x => x.TenantName)
                .NotEmpty().WithMessage("Tenant name is required.")
                .MaximumLength(100).WithMessage("Tenant name cannot exceed 100 characters.");
            RuleFor(x => x.Slug)
                .MaximumLength(50).WithMessage("Slug cannot exceed 50 characters.")
                .NotEmpty().WithMessage("Slug is required.")
                .Matches(@"^[a-z0-9]+(?:-[a-z0-9]+)*\z").WithMessage("Slug must be lowercase and can contain hyphens.");
            RuleFor(x => x.PhoneNumber)
                .NotEmpty().WithMessage("Phone number is required.")
                .Must(phone => phone != null && phone.Count(char.IsDigit) >= 7).WithMessage("Phone number must contain at least 7 digits.")
                .Matches(@"\A\+?[\d\s\-()]{7,20}\z").WithMessage("Invalid phone number format.");
        }
    }
}
