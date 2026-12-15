using FluentAssertions;
using SmartInventory.Provisioning.API.Authorization;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.Authorization
{
    public class FeatureMappingTests
    {
        [Fact]
        public void Should_LoadTheMapping_When_UsingTheRealFile()
        {
            var mapping = FeatureMapping.Load(FeatureMapping.DefaultPath);

            mapping.CapabilitiesByPolicy.Keys.Should().BeEquivalentTo(
                "CanAccessHangfire", "CanManageInvitations", "CanReviewTenantRequest");
        }

        [Fact]
        public void Should_ThrowNamingThePolicy_When_ThePolicyDoesNotExist()
        {
            var act = () => FeatureMapping.Parse("""{ "CanDoAnything": ["anything"] }""");

            act.Should().Throw<InvalidOperationException>().WithMessage("*CanDoAnything*");
        }

        [Theory]
        [InlineData("not json")]
        [InlineData("null")]
        [InlineData("""{ "CanAccessHangfire": "hangfire.access" }""")]
        [InlineData("""{ "CanAccessHangfire": null }""")]
        [InlineData("""{ "CanAccessHangfire": [""] }""")]
        public void Should_Throw_When_TheContentIsInvalid(string json)
        {
            var act = () => FeatureMapping.Parse(json);

            act.Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public void Should_Throw_When_TheFileDoesNotExist()
        {
            var act = () => FeatureMapping.Load("missing-featuremapping.json");

            act.Should().Throw<InvalidOperationException>().WithMessage("*missing-featuremapping.json*");
        }
    }
}
