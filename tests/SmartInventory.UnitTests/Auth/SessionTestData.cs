using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;

namespace SmartInventory.UnitTests.Auth
{
    // Builds the identity entities of the session tests. The navigation properties have private setters because
    // only EF Core fills them, so they are set by reflection.
    internal static class SessionTestData
    {
        public static Tenant CreateTenant(string slug, TenantStatus status = TenantStatus.Active)
        {
            var tenant = Tenant.Create($"{slug} inc", slug);
            tenant.UpdateStatus(status);
            return tenant;
        }

        public static TenantMembership CreateMembership(Tenant tenant, User user, TenantRole role = TenantRole.Member, bool isActive = true)
        {
            var membership = TenantMembership.Create(tenant.Id, user.Id, role);
            Set(membership, nameof(TenantMembership.Tenant), tenant);
            Set(membership, nameof(TenantMembership.User), user);
            Set(membership, nameof(TenantMembership.IsActive), isActive);
            return membership;
        }

        private static void Set(TenantMembership membership, string property, object value) =>
            typeof(TenantMembership).GetProperty(property)!.SetValue(membership, value);
    }
}
