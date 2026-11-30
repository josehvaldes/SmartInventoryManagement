using SmartInventory.Domain.Entities;
using SmartInventory.Domain.Enums;

namespace SmartInventory.Domain.Identity
{
    public class TenantRequest: BaseEntity
    {
        public Guid Id { get; set; }
        public string OwnerName { get; set; } = string.Empty;
        public string OwnerEmail { get; set; } = string.Empty;
        
        public string TenantName { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public TenantRequestStatus Status { get; set; } = TenantRequestStatus.Requested;
        
        public string ErrorMessage { get; set; } = string.Empty;
        public string? InvitationCode { get; set; }

        private TenantRequest()
        {
        }

        public static TenantRequest Create(string name, string slug, string ownerName, string ownerEmail, string phoneNumber)
        {
            var tenantRequest = new TenantRequest
            {
                Id = Guid.NewGuid(),
                TenantName = name,
                Slug = slug,
                OwnerName = ownerName,
                OwnerEmail = ownerEmail,
                PhoneNumber = phoneNumber,
                Status = TenantRequestStatus.Requested
            };
            return tenantRequest;
        }
    }
}
