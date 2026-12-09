using Microsoft.Identity.Web;
using SmartInventory.Provisioning.Application.Common.Interfaces;

namespace SmartInventory.Provisioning.API.Services
{
    /// <summary>
    /// Reads the administrator's identity from the Entra ID token claims.
    /// <see cref="ClaimsPrincipalExtensions"/> handles both the short (<c>oid</c>) and the mapped URI claim types.
    /// </summary>
    public class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
    {
        public string? UserId => httpContextAccessor.HttpContext?.User.GetObjectId();

        public string? UserName
        {
            get
            {
                var user = httpContextAccessor.HttpContext?.User;
                if (user is null)
                {
                    return null;
                }
                var name = user.GetDisplayName();
                return string.IsNullOrWhiteSpace(name) ? user.FindFirst("name")?.Value : name;
            }
        }
    }
}
