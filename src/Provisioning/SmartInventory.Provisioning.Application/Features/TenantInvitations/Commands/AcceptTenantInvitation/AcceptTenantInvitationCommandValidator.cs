using FluentValidation;

namespace SmartInventory.Provisioning.Application.Features.TenantInvitations.Commands.AcceptTenantInvitation
{
    public class AcceptTenantInvitationCommandValidator : AbstractValidator<AcceptTenantInvitationCommand>
    {
        // Generated codes are 43 characters; the limit only rejects obvious garbage before hashing.
        public const int CodeMaxLength = 100;

        public AcceptTenantInvitationCommandValidator()
        {
            RuleFor(x => x.Code)
                .NotEmpty().WithMessage("Invitation code is required.")
                .MaximumLength(CodeMaxLength).WithMessage($"Invitation code cannot exceed {CodeMaxLength} characters.");
        }
    }
}
