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
    }
}
