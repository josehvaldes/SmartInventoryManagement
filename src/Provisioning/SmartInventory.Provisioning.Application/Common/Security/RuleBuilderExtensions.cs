using FluentValidation;

namespace SmartInventory.Provisioning.Application.Common.Security
{
    public static class RuleBuilderExtensions
    {
        public static IRuleBuilderOptions<T, string> Password<T>(this IRuleBuilder<T, string> ruleBuilder, int minimumLength = 12, int maximumLength = 128)
        {
            return ruleBuilder
                .NotEmpty().WithMessage("Password is required.")
                .MinimumLength(minimumLength).WithMessage($"Password must be at least {minimumLength} characters long.")
                .MaximumLength(maximumLength).WithMessage($"Password cannot exceed {maximumLength} characters.");
        }
    }
}
