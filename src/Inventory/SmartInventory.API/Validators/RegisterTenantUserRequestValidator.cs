using FluentValidation;
using SmartInventory.Application.Features.Users.Commands.RegisterTenantUser;
using SmartInventory.Contracts.Requests.Users;
using SmartInventory.Identity.Abstractions.Security;

namespace SmartInventory.API.Validators
{
    public class RegisterTenantUserRequestValidator : AbstractValidator<RegisterTenantUserRequest>
    {
        public RegisterTenantUserRequestValidator()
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
                .Must(BeAnAssignableRole).WithMessage("Role must be Manager or Member.");
        }

        // By name only: Enum.TryParse would also accept the number of a role.
        private static bool BeAnAssignableRole(string? role) =>
            RegisterTenantUserCommandValidator.AssignableRoles
                .Any(assignable => string.Equals(assignable.ToString(), role, StringComparison.OrdinalIgnoreCase));
    }
}
