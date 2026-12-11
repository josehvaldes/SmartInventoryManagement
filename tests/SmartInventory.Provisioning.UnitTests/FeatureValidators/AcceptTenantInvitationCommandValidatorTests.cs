using FluentAssertions;
using SmartInventory.Provisioning.Application.Features.TenantInvitations.Commands.AcceptTenantInvitation;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.FeatureValidators
{
    public class AcceptTenantInvitationCommandValidatorTests
    {
        private readonly AcceptTenantInvitationCommandValidator _validator = new();

        [Fact]
        public void Should_Pass_When_CodeIsPresent()
        {
            _validator.Validate(new AcceptTenantInvitationCommand("abcDEF123_-")).IsValid.Should().BeTrue();
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Should_Fail_When_CodeIsMissing(string code)
        {
            _validator.Validate(new AcceptTenantInvitationCommand(code)).IsValid.Should().BeFalse();
        }

        [Fact]
        public void Should_Fail_When_CodeIsTooLong()
        {
            var code = new string('a', AcceptTenantInvitationCommandValidator.CodeMaxLength + 1);

            _validator.Validate(new AcceptTenantInvitationCommand(code)).IsValid.Should().BeFalse();
        }
    }
}
