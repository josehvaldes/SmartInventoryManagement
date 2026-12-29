using FluentAssertions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantSetup.Commands;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.FeatureValidators
{
    public class ExistingOwnerTenantSetupCommandValidatorTests
    {
        private readonly ExistingOwnerTenantSetupCommandValidator _validator = new();

        [Theory]
        [InlineData("StrongPassword123")]
        [InlineData("old")] // Shorter than the rule for new passwords.
        public void Should_Pass_When_CodeAndPasswordArePresent(string password)
        {
            _validator.Validate(new ExistingOwnerTenantSetupCommand("code", password)).IsValid.Should().BeTrue();
        }

        [Theory]
        [InlineData("", "password", nameof(ExistingOwnerTenantSetupCommand.Code))]
        [InlineData("code", "", nameof(ExistingOwnerTenantSetupCommand.Password))]
        public void Should_FailOnTheField_When_ItIsMissing(string code, string password, string property)
        {
            var result = _validator.Validate(new ExistingOwnerTenantSetupCommand(code, password));

            result.Errors.Should().ContainSingle().Which.PropertyName.Should().Be(property);
        }

        [Fact]
        public void Should_BeSensitive_When_Logged()
        {
            typeof(ExistingOwnerTenantSetupCommand).Should().Implement<ISensitiveRequest>();
        }
    }
}
