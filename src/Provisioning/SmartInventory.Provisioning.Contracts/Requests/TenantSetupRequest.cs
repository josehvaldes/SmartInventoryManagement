
namespace SmartInventory.Provisioning.Contracts.Requests
{
    public class TenantSetupRequest 
    {
        public string Code { get; set; } = string.Empty;
        public string TenantUsername { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string ConfirmPassword { get; set; } = string.Empty;

    }
}
