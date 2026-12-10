using SmartInventory.Domain.Enums;

namespace SmartInventory.Provisioning.Application.Features.TenantInvitations.DTO
{
    // Property names match AcceptTenantInvitationResponse so Mapster maps them by convention.
    public class AcceptTenantInvitationResultDto
    {
        public Guid TenantRequestId { get; set; }

        // TenantRequestStatus after the acceptance attempt, as text.
        public string Status { get; set; } = string.Empty;

        // Not part of the response: the endpoint turns it into the HTTP status code.
        public InvitationAcceptanceResult Result { get; set; }
    }
}
