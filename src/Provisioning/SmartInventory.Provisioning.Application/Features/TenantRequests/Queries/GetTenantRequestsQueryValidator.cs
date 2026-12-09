using FluentValidation;
using SmartInventory.Domain.Enums;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Queries
{
    public class GetTenantRequestsQueryValidator : AbstractValidator<GetTenantRequestsQuery>
    {
        public const int MaxPageSize = 100;

        public GetTenantRequestsQueryValidator()
        {
            RuleFor(x => x.Status)
                .Must(BeAKnownStatus)
                .When(x => !string.IsNullOrWhiteSpace(x.Status))
                .WithMessage($"Status must be one of: {string.Join(", ", Enum.GetNames<TenantRequestStatus>())}.");

            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1).WithMessage("Page number must be at least 1.");

            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, MaxPageSize).WithMessage($"Page size must be between 1 and {MaxPageSize}.");
        }

        // Names only: Enum.TryParse would also accept numbers such as "1".
        private static bool BeAKnownStatus(string? status) =>
            Enum.GetNames<TenantRequestStatus>().Contains(status, StringComparer.OrdinalIgnoreCase);
    }
}
