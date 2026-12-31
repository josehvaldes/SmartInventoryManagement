using FluentValidation;

namespace SmartInventory.Application.Common.Paging
{
    /// <summary>The limits of every paged endpoint, shared by the request and the query validators.</summary>
    public static class PagingRuleExtensions
    {
        public const int MaxPageSize = 100;

        public static IRuleBuilderOptions<T, int> PageNumber<T>(this IRuleBuilder<T, int> ruleBuilder) =>
            ruleBuilder.GreaterThanOrEqualTo(1).WithMessage("Page number must be at least 1.");

        public static IRuleBuilderOptions<T, int> PageSize<T>(this IRuleBuilder<T, int> ruleBuilder) =>
            ruleBuilder.InclusiveBetween(1, MaxPageSize).WithMessage($"Page size must be between 1 and {MaxPageSize}.");
    }
}
