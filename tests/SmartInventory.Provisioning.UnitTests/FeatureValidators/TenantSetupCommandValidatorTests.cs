using FluentAssertions;
using SmartInventory.Provisioning.Application.Features.TenantSetup.Commands;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.FeatureValidators
{
    public class TenantSetupCommandValidatorTests
    {
        private readonly TenantSetupCommandValidator _validator = new();

        public static TenantSetupCommand CreateValidCommand() =>
            new("valid-invitation-code", "John Doe", "john.owner", "StrongPassword123");

        [Fact]
        public void Should_Pass_When_CommandIsValid()
        {
            var result = _validator.Validate(CreateValidCommand());

            result.IsValid.Should().BeTrue();
        }

        [Fact]
        public void Should_Pass_When_ValuesUseMinimumAndMaximumLengths()
        {
            var minimumCommand = new TenantSetupCommand("code", "J", "abc", "Password1234");
            var maximumCommand = CreateValidCommand() with
            {
                OwnerName = new string('N', 100),
                TenantUsername = new string('u', 100),
                Password = new string('P', 128)
            };

            _validator.Validate(minimumCommand).IsValid.Should().BeTrue();
            _validator.Validate(maximumCommand).IsValid.Should().BeTrue();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Should_Fail_When_CodeIsMissing(string? code)
        {
            var result = _validator.Validate(CreateValidCommand() with { Code = code! });

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupCommand.Code) &&
                error.ErrorMessage == "Code is required.");
        }

        [Theory]
        [InlineData("", "Owner Name is required.")]
        public void Should_Fail_When_OwnerNameIsInvalid(string ownerName, string expectedMessage)
        {
            var result = _validator.Validate(CreateValidCommand() with { OwnerName = ownerName });

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupCommand.OwnerName) &&
                error.ErrorMessage == expectedMessage);
        }

        [Fact]
        public void Should_Fail_When_OwnerNameExceedsMaximumLength()
        {
            var result = _validator.Validate(CreateValidCommand() with
            {
                OwnerName = new string('N', 101)
            });

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupCommand.OwnerName) &&
                error.ErrorMessage == "Owner Name cannot exceed 100 characters.");
        }

        [Theory]
        [InlineData("", "Tenant Username is required.")]
        [InlineData("ab", "Tenant Username must be at least 3 characters long.")]
        [InlineData("john owner", "Only letters, numbers, '.', '-', and '_' are allowed.")]
        [InlineData("john@owner", "Only letters, numbers, '.', '-', and '_' are allowed.")]
        [InlineData("john.owner\n", "Only letters, numbers, '.', '-', and '_' are allowed.")]
        public void Should_Fail_When_TenantUsernameIsInvalid(string username, string expectedMessage)
        {
            var result = _validator.Validate(CreateValidCommand() with { TenantUsername = username });

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupCommand.TenantUsername) &&
                error.ErrorMessage == expectedMessage);
        }

        [Fact]
        public void Should_Fail_When_TenantUsernameExceedsMaximumLength()
        {
            var result = _validator.Validate(CreateValidCommand() with
            {
                TenantUsername = new string('u', 101)
            });

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupCommand.TenantUsername) &&
                error.ErrorMessage == "Tenant Username cannot exceed 100 characters.");
        }

        [Theory]
        [InlineData("", "Password is required.")]
        [InlineData("short", "Password must be at least 12 characters long.")]
        public void Should_Fail_When_PasswordIsInvalid(string password, string expectedMessage)
        {
            var result = _validator.Validate(CreateValidCommand() with { Password = password });

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupCommand.Password) &&
                error.ErrorMessage == expectedMessage);
        }

        [Fact]
        public void Should_Fail_When_PasswordExceedsMaximumLength()
        {
            var result = _validator.Validate(CreateValidCommand() with
            {
                Password = new string('P', 129)
            });

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupCommand.Password) &&
                error.ErrorMessage == "Password cannot exceed 128 characters.");
        }
    }
}
