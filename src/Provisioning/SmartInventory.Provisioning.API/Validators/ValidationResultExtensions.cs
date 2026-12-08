using FluentValidation.Results;
using SmartInventory.Provisioning.Application.Common.Exceptions;

namespace SmartInventory.Provisioning.API.Validators
{
    public static class ValidationResultExtensions
    {
        public static void ThrowIfInvalid(this ValidationResult result)
        {
            if (result.IsValid) return;

            var errors = result.Errors
                .GroupBy(f => f.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(f => f.ErrorMessage).Distinct().ToArray());

            throw new ValidationException(errors);
        }
    }
}
