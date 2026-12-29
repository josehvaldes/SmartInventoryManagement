using SmartInventory.Domain.Enums;

namespace SmartInventory.Provisioning.Application.Features.TenantInvitations.DTO
{
    // Property names match AcceptTenantInvitationResponse so Mapster maps them by convention.
    public class AcceptTenantInvitationResultDto
    {
        public Guid TenantRequestId { get; set; }

        // TenantRequestStatus after the acceptance attempt, as text.
        public string Status { get; set; } = string.Empty;

        // The name of the tenant.
        public string TenantName { get; set; } = string.Empty;
        
        // The slug of the tenant.
        public string Slug { get; set; } = string.Empty;
        
        // The name of the tenant owner.
        public string OwnerName { get; set; } = string.Empty;
        
        // The email of the tenant owner.
        public string OwnerEmail { get; set; } = string.Empty;

        // A user, active or not, already has the owner's email.
        public bool OwnerHasAccount { get; set; }

        // Not part of the response: the endpoint turns it into the HTTP status code.
        public InvitationAcceptanceResult Result { get; set; }

        

    }
}
