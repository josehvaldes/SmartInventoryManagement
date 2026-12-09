namespace SmartInventory.Provisioning.Contracts.Responses
{
    // The invitation code is intentionally not exposed: it is sent to the owner by the invitation flow (Feature 0002).
    public class TenantRequestResponse
    {
        public Guid Id { get; set; }
        public string TenantName { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string OwnerEmail { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public string? DecidedBy { get; set; }
        public DateTime? DecidedAt { get; set; }
        public string? DecisionReason { get; set; }

        public IReadOnlyList<Link> Links { get; set; } = new List<Link>();
    }
}
