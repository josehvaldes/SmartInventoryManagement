namespace SmartInventory.Provisioning.Contracts.Responses
{
    /// <summary>
    /// The invitation is accepted (or was already accepted). The provisioning wizard uses <see cref="TenantRequestId"/>.
    /// </summary>
    public class AcceptTenantInvitationResponse
    {
        public Guid TenantRequestId { get; set; }

        /// <summary>Tenant request status: <c>Provisioning</c> or <c>Completed</c>.</summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>The name of the tenant.</summary>
        public string TenantName { get; set; } = string.Empty;

        /// <summary>The slug of the tenant.</summary>
        public string Slug { get; set; } = string.Empty;

        /// <summary>The name of the tenant owner.</summary>
        public string OwnerName { get; set; } = string.Empty;

        /// <summary>The email of the tenant owner.</summary>
        public string OwnerEmail { get; set; } = string.Empty;

        /// <summary>The owner already has an account: set up the tenant with <c>tenantsetup/existing-owner</c>.</summary>
        public bool OwnerHasAccount { get; set; }
    }
}
