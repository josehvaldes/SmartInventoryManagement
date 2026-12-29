using FluentAssertions;
using SmartInventory.Provisioning.API.Validators;
using SmartInventory.Provisioning.Contracts.Requests;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.ApiValidators
{
    public class ExistingOwnerTenantSetupRequestValidatorTests
    {
        private readonly ExistingOwnerTenantSetupRequestValidator _validator = new();

        [Theory]
        [InlineData("StrongPassword123")]
        [InlineData("old")] // Shorter than the rule for new passwords.
        public void Should_Pass_When_CodeAndPasswordArePresent(string password)
        {
            var request = new ExistingOwnerTenantSetupRequest { Code = "code", Password = password };

            _validator.Validate(request).IsValid.Should().BeTrue();
        }

        [Theory]
        [InlineData(null, "password", nameof(ExistingOwnerTenantSetupRequest.Code))]
        [InlineData("", "password", nameof(ExistingOwnerTenantSetupRequest.Code))]
        [InlineData("code", null, nameof(ExistingOwnerTenantSetupRequest.Password))]
        [InlineData("code", "", nameof(ExistingOwnerTenantSetupRequest.Password))]
        public void Should_FailOnTheField_When_ItIsMissing(string? code, string? password, string property)
        {
            var result = _validator.Validate(new ExistingOwnerTenantSetupRequest { Code = code!, Password = password! });

            result.Errors.Should().ContainSingle().Which.PropertyName.Should().Be(property);
        }
    }
}
