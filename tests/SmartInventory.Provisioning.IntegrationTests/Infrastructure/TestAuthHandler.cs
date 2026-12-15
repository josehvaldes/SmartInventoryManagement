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
        public const string DefaultToken = "test-user";
        private const string DefaultRole = "PlatformAdmin";

        /// <summary>"test-user" signs in as PlatformAdmin; "test-user:RoleA,RoleB" signs in with exactly those roles ("test-user:" has none).</summary>
        public static string TokenWithRoles(params string[] roles) => $"{DefaultToken}:{string.Join(',', roles)}";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync() 
        {
            var authorization = Request.Headers.Authorization.ToString();

            if (string.IsNullOrEmpty(authorization))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            const string bearerPrefix = "Bearer ";
            var token = authorization.StartsWith(bearerPrefix, StringComparison.Ordinal)
                ? authorization[bearerPrefix.Length..]
                : authorization;

            string[] roles;
            if (token == DefaultToken)
            {
                roles = [DefaultRole];
            }
            else if (token.StartsWith(DefaultToken + ":", StringComparison.Ordinal))
            {
                roles = token[(DefaultToken.Length + 1)..]
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            }
            else
            {
                return Task.FromResult(AuthenticateResult.Fail("Invalid test token."));
            }

            var claims = new List<Claim>
            {
                new Claim("oid", "11111111-1111-1111-1111-111111111111"),
                new Claim(ClaimTypes.NameIdentifier, "test-user-id"),
                new Claim(ClaimTypes.Name, "Test User"),
                // Entra ID tokens carry the display name in the "name" claim; whoami reads it.
                new Claim("name", "Test User"),
            };
            // PlatformAdmin, the default, is allowed on all the provisioning endpoints (feature 0003).
            claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

            var identity = new ClaimsIdentity(claims, SchemeName);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, SchemeName);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
