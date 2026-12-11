namespace SmartInventory.Provisioning.Jobs.Settings
{
    public sealed class TenantInvitationSettings
    {
        public const string SectionName = "TenantInvitation";

        // How long the owner has to accept the invitation.
        public int TimeToLiveDays { get; init; } = 7;

        // Base URL of the provisioning UI (the frontend, not the API). The email links to {RedirectUrl}/provisioning?code=...
        public string RedirectUrl { get; init; } = string.Empty;
    }
}
