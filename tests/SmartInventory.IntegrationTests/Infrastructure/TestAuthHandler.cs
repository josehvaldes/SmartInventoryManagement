using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartInventory.Application.Common.Tenants;
using SmartInventory.Domain.Entities;
using SmartInventory.Domain.Enums;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace SmartInventory.IntegrationTests.Infrastructure
{
    public class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "TestScheme";
        public const string InvalidToken = "invalid";
        public const string NoMembershipToken = "no-membership";
        private const string TestUserPrefix = "test-user:";

        public static string UserToken(Guid userId, TenantRole role, Guid? tenantId = null) =>
                    $"{TestUserPrefix}{userId}:{role}:{tenantId ?? SystemTenants.LegacyTenantId}";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var authorization = Request.Headers.Authorization.ToString();
            if (authorization.Contains(InvalidToken, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(AuthenticateResult.Fail("Invalid test token."));
            }
            var userId = authorization.Contains(NoMembershipToken, StringComparison.OrdinalIgnoreCase)
                        ? Guid.NewGuid()
                        : SystemTenants.LegacyUserId;
            var role = TenantRole.Admin;
            var tenantId = SystemTenants.LegacyTenantId;

            var prefix = $"Bearer {TestUserPrefix}";
            if (authorization.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var parts = authorization[prefix.Length..].Split(':');
                if (parts.Length != 3 || 
                    !Guid.TryParse(parts[0], out userId) || userId == Guid.Empty ||
                    !Enum.TryParse(parts[1], out role) || !Enum.IsDefined(role) ||
                    !Guid.TryParse(parts[2], out tenantId) || tenantId == Guid.Empty)
                {
                    return Task.FromResult(AuthenticateResult.Fail("Invalid test user token."));
                }
            }

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, "legacyuser"),
                new Claim(TenantConstants.TenantIdClaimType, tenantId.ToString()),
                new Claim(TenantConstants.TenantRoleClaimType, role.ToString()),
                new Claim("scope", "fleet:read"),
            };

            var identity = new ClaimsIdentity(claims, SchemeName);
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
