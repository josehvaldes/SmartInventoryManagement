
using SmartInventory.Domain.Enums;

namespace SmartInventory.Provisioning.Application.Features.TenantSetup.DTO
{
    public class TenantSetupDto
    {
        public Guid TenantId { get; set; }
        public Guid UserId { get; set; }
        public TenantRole Role { get; set; }
        public TenantStatus TenantStatus { get; set; }
        public TenantRequestStatus TenantRequestStatus { get; set; }
        public string TenantName { get; set; } = string.Empty;
        public string TenantSlug { get; set; } = string.Empty;
        public string TenantUsername { get; set; } = string.Empty;
        public string TenantOwnerEmail { get; set; } = string.Empty;

    }
}
