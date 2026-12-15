using Microsoft.Identity.Web;
using SmartInventory.Provisioning.Contracts.Responses;
using System.Security.Claims;

namespace SmartInventory.Provisioning.API.Authorization
{
    /// <summary>Reads the parts of the <c>whoami</c> response that come from the Entra ID token claims.</summary>
    public static class WhoAmIClaims
    {
        // Not GetDisplayName(): it prefers preferred_username (the sign-in address) over the name.
        public static WhoAmIUser GetUser(ClaimsPrincipal principal) => new()
        {
            Id = principal.GetObjectId(),
            DisplayName = FindValue(principal, "name"),
            // The JWT handler renames the "email" claim to ClaimTypes.Email.
            Email = FindValue(principal, "email")
                ?? FindValue(principal, ClaimTypes.Email)
                ?? FindValue(principal, "preferred_username"),
        };

        /// <summary>The provisioning roles of the user, sorted. Other roles in the token are ignored.</summary>
        public static string[] GetRoles(ClaimsPrincipal principal) =>
            [.. ProvisioningRoles.All.Where(principal.IsInRole).Order(StringComparer.Ordinal)];

        private static string? FindValue(ClaimsPrincipal principal, string claimType)
        {
            var value = principal.FindFirst(claimType)?.Value;
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
    }
}
