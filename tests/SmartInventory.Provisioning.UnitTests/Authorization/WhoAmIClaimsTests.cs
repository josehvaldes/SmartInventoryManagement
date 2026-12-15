using FluentAssertions;
using SmartInventory.Provisioning.API.Authorization;
using System.Security.Claims;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.Authorization
{
    public class WhoAmIClaimsTests
    {
        [Fact]
        public void Should_UseNameAndEmail_When_AllClaimsArePresent()
        {
            var user = WhoAmIClaims.GetUser(CreatePrincipal(
                ("oid", "object-id"), ("name", "John Smith"), ("email", "john@company.com"), ("preferred_username", "jsmith@company.com")));

            user.Id.Should().Be("object-id");
            user.DisplayName.Should().Be("John Smith");
            user.Email.Should().Be("john@company.com");
        }

        [Fact]
        public void Should_UseEmail_When_TheJwtHandlerRenamedTheClaim()
        {
            var user = WhoAmIClaims.GetUser(CreatePrincipal(
                (ClaimTypes.Email, "john@company.com"), ("preferred_username", "jsmith@company.com")));

            user.Email.Should().Be("john@company.com");
        }

        [Fact]
        public void Should_UsePreferredUsernameAsEmail_When_EmailIsMissing()
        {
            var user = WhoAmIClaims.GetUser(CreatePrincipal(("name", "John Smith"), ("preferred_username", "jsmith@company.com")));

            user.DisplayName.Should().Be("John Smith");
            user.Email.Should().Be("jsmith@company.com");
        }

        [Fact]
        public void Should_ReturnNullEmail_When_NoEmailClaimIsPresent()
        {
            var user = WhoAmIClaims.GetUser(CreatePrincipal(("name", "John Smith")));

            user.Email.Should().BeNull();
        }

        [Fact]
        public void Should_ReturnOnlySortedProvisioningRoles_When_TokenHasOtherRoles()
        {
            var roles = WhoAmIClaims.GetRoles(CreatePrincipal(
                (ClaimTypes.Role, "PlatformOperator"), (ClaimTypes.Role, "UnknownRole"), (ClaimTypes.Role, "InvitationApprover")));

            roles.Should().Equal("InvitationApprover", "PlatformOperator");
        }

        private static ClaimsPrincipal CreatePrincipal(params (string Type, string Value)[] claims) =>
            new(new ClaimsIdentity(claims.Select(claim => new Claim(claim.Type, claim.Value)), "Test"));
    }
}
