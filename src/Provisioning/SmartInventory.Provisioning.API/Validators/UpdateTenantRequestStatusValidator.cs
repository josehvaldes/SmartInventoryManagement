using FluentValidation;
using SmartInventory.Provisioning.Contracts.Requests;

namespace SmartInventory.Provisioning.API.Validators
{
    // PATCH /tenantrequests/{id} is for administrator decisions only.
    // User and system transitions (Provisioning, Completed, Expired) get their own endpoints.
    public class UpdateTenantRequestStatusValidator : AbstractValidator<UpdateTenantRequestStatusRequest>
    {
        public const string Invited = "Invited";
        public const string Rejected = "Rejected";

        public UpdateTenantRequestStatusValidator()
        {
            RuleFor(x => x.Status)
                .NotEmpty().WithMessage("Status is required.")
                .Must(status => IsStatus(status, Invited) || IsStatus(status, Rejected))
                .WithMessage("Status must be Invited or Rejected.");

            RuleFor(x => x.Reason)
                .NotEmpty().When(x => IsStatus(x.Status, Rejected))
                .WithMessage("A reason is required to reject a tenant request.");

            RuleFor(x => x.Reason)
                .MaximumLength(500).WithMessage("Reason cannot exceed 500 characters.");
        }

        private static bool IsStatus(string? value, string status) =>
            string.Equals(value?.Trim(), status, StringComparison.OrdinalIgnoreCase);
    }
}
