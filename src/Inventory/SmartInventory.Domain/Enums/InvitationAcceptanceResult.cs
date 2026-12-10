namespace SmartInventory.Domain.Enums
{
    // Outcome of TenantRequest.AcceptInvitation (Feature 0002).
    public enum InvitationAcceptanceResult
    {
        Accepted = 0,
        AlreadyAccepted = 1,
        Expired = 2,
        Revoked = 3,
    }
}
