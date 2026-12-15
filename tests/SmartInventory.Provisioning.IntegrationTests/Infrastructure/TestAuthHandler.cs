using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace SmartInventory.Provisioning.IntegrationTests.Infrastructure
{
    public class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "TestScheme";
        public const string InvalidToken = "invalid";
        public const string NoMembershipToken = "no-membership";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync() 
        {
            var authorization = Request.Headers.Authorization.ToString();

            if (string.IsNullOrEmpty(authorization))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            if (authorization != "Bearer test-user")
            {
                return Task.FromResult(AuthenticateResult.Fail("Invalid test token."));
            }

            var claims = new[]
            {
                new Claim("oid", "11111111-1111-1111-1111-111111111111"),
                new Claim(ClaimTypes.NameIdentifier, "test-user-id"),
                new Claim(ClaimTypes.Name, "Test User"),
                // All the provisioning endpoints are allowed for this role (feature 0003).
                new Claim(ClaimTypes.Role, "PlatformAdmin")
            };

            var identity = new ClaimsIdentity(claims, SchemeName);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, SchemeName);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
