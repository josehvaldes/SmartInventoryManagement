namespace SmartInventory.Provisioning.Contracts.Requests
{
    /// <summary>
    /// The tenant owner accepts the invitation with the code from the invitation email.
    /// </summary>
    public class AcceptTenantInvitationRequest
    {
        public string Code { get; set; } = string.Empty;
    }
}
