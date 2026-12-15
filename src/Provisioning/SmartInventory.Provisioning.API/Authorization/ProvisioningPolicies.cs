namespace SmartInventory.Provisioning.API.Authorization
{
    public static class ProvisioningPolicies
    {
        public const string CanAccessApiHealth = "CanAccessApiHealth";
        public const string CanAccessHangfire = "CanAccessHangfire";
        public const string CanManageInvitations = "CanManageInvitations";
        public const string CanReviewTenantRequest = "CanReviewTenantRequest";

        /// <summary>The user has at least one of the provisioning roles.</summary>
        public const string CanAccessProvisioning = "CanAccessProvisioning";

        /// <summary>The roles that satisfy each policy; any one of them is enough.</summary>
        public static IReadOnlyDictionary<string, string[]> RolesByPolicy { get; } = new Dictionary<string, string[]>
        {
            [CanAccessApiHealth] = [ProvisioningRoles.PlatformAdmin],
            [CanAccessHangfire] = [ProvisioningRoles.PlatformAdmin, ProvisioningRoles.PlatformOperator],
            [CanManageInvitations] = [ProvisioningRoles.PlatformAdmin, ProvisioningRoles.PlatformOperator, ProvisioningRoles.InvitationApprover],
            [CanReviewTenantRequest] = [ProvisioningRoles.PlatformAdmin, ProvisioningRoles.InvitationApprover],
            [CanAccessProvisioning] = [.. ProvisioningRoles.All],
        };
    }
}
