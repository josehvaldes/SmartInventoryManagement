using SmartInventory.Domain.Identity;

namespace SmartInventory.Provisioning.UnitTests.TenantRequests
{
    internal static class TenantInvitationTestExtensions
    {
        // There is no revoke flow yet (Feature 0002), so tests set RevokedAt through its private setter.
        // Replace this with the domain method once it exists.
        public static void MarkAsRevoked(this TenantInvitation invitation, DateTime utcNow) =>
            typeof(TenantInvitation).GetProperty(nameof(TenantInvitation.RevokedAt))!.SetValue(invitation, utcNow);
    }
}
