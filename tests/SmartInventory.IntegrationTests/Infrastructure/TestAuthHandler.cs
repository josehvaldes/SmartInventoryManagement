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

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, "legacyuser"),
                new Claim(TenantConstants.TenantIdClaimType, SystemTenants.LegacyTenantId.ToString()),
                new Claim(TenantConstants.TenantRoleClaimType, TenantRole.Admin.ToString()),
                new Claim("scope", "fleet:read"),
            };

            var identity = new ClaimsIdentity(claims, SchemeName);
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
