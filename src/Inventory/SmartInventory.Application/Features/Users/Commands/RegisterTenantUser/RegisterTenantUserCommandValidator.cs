using FluentValidation;
using SmartInventory.Domain.Enums;
using SmartInventory.Identity.Abstractions.Security;

namespace SmartInventory.Application.Features.Users.Commands.RegisterTenantUser
{
    public class RegisterTenantUserCommandValidator : AbstractValidator<RegisterTenantUserCommand>
    {
        // Admin is excluded on purpose: the only admin of a tenant is the owner created by the tenant setup.
        public static readonly TenantRole[] AssignableRoles = [TenantRole.Manager, TenantRole.Member];

        public RegisterTenantUserCommandValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required.")
                .MaximumLength(100).WithMessage("Name cannot exceed 100 characters.");

            RuleFor(x => x.Username).NotEmpty().WithMessage("Username is required.")
                .MinimumLength(3).WithMessage("Username must be at least 3 characters long.")
                .MaximumLength(100).WithMessage("Username cannot exceed 100 characters.")
                .Matches(@"^[a-zA-Z0-9._-]+\z").WithMessage("Only letters, numbers, '.', '-', and '_' are allowed.");

            RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.")
                .MaximumLength(100).WithMessage("Email cannot exceed 100 characters.")
                .EmailAddress().WithMessage("A valid email address is required.");

            RuleFor(x => x.Password).Password();

            RuleFor(x => x.Role)
                .Must(role => AssignableRoles.Contains(role)).WithMessage("Role must be Manager or Member.");
        }
    }
}
