using FluentAssertions;
using SmartInventory.Provisioning.API.Validators;
using SmartInventory.Provisioning.Contracts.Requests;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.ApiValidators
{
    public class AcceptTenantInvitationValidatorTests
    {
        private readonly AcceptTenantInvitationValidator _validator = new();

        [Fact]
        public void Should_Pass_When_CodeIsPresent()
        {
            _validator.Validate(new AcceptTenantInvitationRequest { Code = "abcDEF123_-" }).IsValid.Should().BeTrue();
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Should_Fail_When_CodeIsMissing(string code)
        {
            var result = _validator.Validate(new AcceptTenantInvitationRequest { Code = code });

            result.IsValid.Should().BeFalse();
            result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(AcceptTenantInvitationRequest.Code));
        }

        [Fact]
        public void Should_Fail_When_CodeIsTooLong()
        {
            var result = _validator.Validate(new AcceptTenantInvitationRequest { Code = new string('a', AcceptTenantInvitationValidator.CodeMaxLength + 1) });

            result.IsValid.Should().BeFalse();
        }
    }
}
