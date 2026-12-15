using FluentAssertions;
using SmartInventory.Provisioning.API.Authorization;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.Authorization
{
    public class CapabilityResolverTests
    {
        [Theory]
        [InlineData("PlatformAdmin", "hangfire.access", "invitations.manage", "tenant-requests.review")]
        [InlineData("PlatformOperator", "hangfire.access", "invitations.manage")]
        [InlineData("InvitationApprover", "invitations.manage", "tenant-requests.review")]
        public void Should_ReturnTheCapabilitiesOfTheRole_When_UserHasOneRole(string role, params string[] expectedCapabilities)
        {
            var mapping = FeatureMapping.Load(FeatureMapping.DefaultPath);

            var capabilities = CapabilityResolver.Resolve(PoliciesOf(role), mapping);

            capabilities.Should().Equal(expectedCapabilities);
        }

        [Fact]
        public void Should_CombineSortedCapabilitiesWithoutDuplicates_When_UserHasSeveralRoles()
        {
            var mapping = FeatureMapping.Load(FeatureMapping.DefaultPath);
            var policies = PoliciesOf("InvitationApprover").Concat(PoliciesOf("PlatformOperator"));

            var capabilities = CapabilityResolver.Resolve(policies, mapping);

            capabilities.Should().Equal("hangfire.access", "invitations.manage", "tenant-requests.review");
        }

        [Fact]
        public void Should_IgnoreThePolicy_When_ItIsNotInTheMapping()
        {
            var mapping = FeatureMapping.Parse("""{ "CanAccessHangfire": ["hangfire.access"] }""");

            var capabilities = CapabilityResolver.Resolve(["CanAccessApiHealth", "CanAccessHangfire"], mapping);

            capabilities.Should().Equal("hangfire.access");
        }

        private static IEnumerable<string> PoliciesOf(string role) =>
            ProvisioningPolicies.RolesByPolicy.Where(policy => policy.Value.Contains(role)).Select(policy => policy.Key);
    }
}
