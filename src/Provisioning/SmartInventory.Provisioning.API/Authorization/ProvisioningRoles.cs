namespace SmartInventory.Provisioning.API.Authorization
{
    /// <summary>App roles defined on the API's app registration in Entra ID (the <c>roles</c> claim).</summary>
    public static class ProvisioningRoles
    {
        public const string PlatformAdmin = "PlatformAdmin";
        public const string PlatformOperator = "PlatformOperator";
        public const string InvitationApprover = "InvitationApprover";

        public static IReadOnlyList<string> All { get; } = [PlatformAdmin, PlatformOperator, InvitationApprover];
    }
}
