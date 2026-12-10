using FluentValidation;
using SmartInventory.Provisioning.Contracts.Requests;

namespace SmartInventory.Provisioning.API.Validators
{
    public class AcceptTenantInvitationValidator : AbstractValidator<AcceptTenantInvitationRequest>
    {
        public const int CodeMaxLength = 100;

        public AcceptTenantInvitationValidator()
        {
            RuleFor(x => x.Code)
                .NotEmpty().WithMessage("Invitation code is required.")
                .MaximumLength(CodeMaxLength).WithMessage($"Invitation code cannot exceed {CodeMaxLength} characters.");
        }
    }
}
