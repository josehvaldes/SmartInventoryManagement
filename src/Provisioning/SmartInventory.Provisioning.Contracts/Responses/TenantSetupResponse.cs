namespace SmartInventory.Provisioning.Contracts.Responses
{
    public class TenantSetupResponse
    {
        public Guid TenantId { get; set; }
        public Guid UserId { get; set; }
        public string Role { get; set; } = string.Empty;
        public string TenantStatus { get; set; } = string.Empty;
        public string TenantName { get; set; } = string.Empty;
        public string TenantSlug { get; set; } = string.Empty;
        public string TenantUsername { get; set; } = string.Empty;
        public string TenantOwnerEmail { get; set; } = string.Empty;
    }
}
