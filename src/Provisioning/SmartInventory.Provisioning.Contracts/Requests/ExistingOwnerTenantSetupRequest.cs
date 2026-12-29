namespace SmartInventory.Provisioning.Contracts.Requests
{
    /// <summary>Sets up a tenant for an owner who already has an account.</summary>
    public class ExistingOwnerTenantSetupRequest
    {
        public string Code { get; set; } = string.Empty;

        /// <summary>The current password of the owner's account.</summary>
        public string Password { get; set; } = string.Empty;
    }
}
