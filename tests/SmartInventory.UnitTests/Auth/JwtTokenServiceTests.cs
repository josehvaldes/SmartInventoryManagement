using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.Extensions.Options;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Infrastructure.Auth;
using SmartInventory.Infrastructure.Settings;
using Xunit;

namespace SmartInventory.UnitTests.Auth
{
    public class JwtTokenServiceTests
    {
        [Fact]
        public void Should_ContainTenantClaimsAndNoGlobalRole_When_AccessTokenIsGenerated()
        {
            var service = new JwtTokenService(Options.Create(new JwtSettings
            {
                Secret = "unit-test-signing-key-with-enough-length",
                Issuer = "test-issuer",
                Audience = "test-audience"
            }));
            var user = User.CreateActive("John Doe", "john.owner", "john@contoso.com", "hash");
            var tenantId = Guid.NewGuid();

            var token = service.GenerateAccessToken(user, TenantMembership.Create(tenantId, user.Id, TenantRole.Admin));

            // Claim names are literals on purpose: they are the contract of the token (ADR 0004).
            var claims = new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.ToList();
            claims.Should().ContainSingle(claim => claim.Type == "tenantid").Which.Value.Should().Be(tenantId.ToString());
            claims.Should().ContainSingle(claim => claim.Type == "tenantrole").Which.Value.Should().Be("Admin");
            claims.Should().NotContain(claim => claim.Type == ClaimTypes.Role || claim.Type == "role");
        }
    }
}
