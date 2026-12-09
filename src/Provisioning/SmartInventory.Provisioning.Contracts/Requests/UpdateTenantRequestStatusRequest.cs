namespace SmartInventory.Provisioning.Contracts.Requests
{
    /// <summary>
    /// Administrator decision: <c>Invited</c> (accept, reason optional) or <c>Rejected</c> (reason required).
    /// </summary>
    public class UpdateTenantRequestStatusRequest
    {
        public string Status { get; set; } = string.Empty;
        public string? Reason { get; set; }
    }
}
