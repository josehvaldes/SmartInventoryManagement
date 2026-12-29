using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Security;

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

        public static RefreshToken CreateRefreshToken(string rawToken, User user, Tenant tenant, DateTime? expiresAt = null)
        {
            var token = RefreshToken.Issue(Hash.ComputeSha256Hash(rawToken), user.Id, tenant.Id, expiresAt ?? DateTime.UtcNow.AddDays(1));
            Set(token, nameof(RefreshToken.User), user);
            return token;
        }

        private static void Set<T>(T entity, string property, object value) =>
            typeof(T).GetProperty(property)!.SetValue(entity, value);
    }
}
