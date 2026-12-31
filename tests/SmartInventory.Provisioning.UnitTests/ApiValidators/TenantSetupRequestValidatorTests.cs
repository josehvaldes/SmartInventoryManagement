using FluentAssertions;
using SmartInventory.Provisioning.API.Validators;
using SmartInventory.Provisioning.Contracts.Requests;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.ApiValidators
{
    public class TenantSetupRequestValidatorTests
    {
        private readonly TenantSetupRequestValidator _validator = new();

        public static TenantSetupRequest CreateValidRequest()
        {
            return new TenantSetupRequest
            {
                Code = "valid-invitation-code",
                OwnerName = "John Doe",
                TenantUsername = "john.owner",
                Password = "StrongPassword123",
                ConfirmPassword = "StrongPassword123"
            };
        }

        [Fact]
        public void Should_Pass_When_RequestIsValid()
        {
            var result = _validator.Validate(CreateValidRequest());

            result.IsValid.Should().BeTrue();
        }

        [Fact]
        public void Should_Pass_When_ValuesUseMaximumLengths()
        {
            var request = CreateValidRequest();
            request.OwnerName = new string('N', 100);
            request.TenantUsername = new string('u', 100);
            request.Password = new string('P', 128);
            request.ConfirmPassword = request.Password;

            var result = _validator.Validate(request);

            result.IsValid.Should().BeTrue();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Should_Fail_When_CodeIsMissing(string? code)
        {
            var request = CreateValidRequest();
            request.Code = code!;

            var result = _validator.Validate(request);

            result.Errors.Should().ContainSingle(error =>
                error.PropertyName == nameof(TenantSetupRequest.Code) &&
                error.ErrorMessage == "Code is required.");
        }

        [Theory]
        [InlineData("", "Owner Name is required.")]
        public void Should_Fail_When_OwnerNameIsInvalid(string ownerName, string expectedMessage)
        {
            var request = CreateValidRequest();
            request.OwnerName = ownerName;

            var result = _validator.Validate(request);

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupRequest.OwnerName) &&
                error.ErrorMessage == expectedMessage);
        }

        [Fact]
        public void Should_Pass_When_OwnerNameIsShort()
        {
            var request = CreateValidRequest();
            request.OwnerName = "Li";

            _validator.Validate(request).IsValid.Should().BeTrue();
        }

        [Fact]
        public void Should_Fail_When_OwnerNameExceedsMaximumLength()
        {
            var request = CreateValidRequest();
            request.OwnerName = new string('N', 101);

            var result = _validator.Validate(request);

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupRequest.OwnerName) &&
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
            var request = CreateValidRequest();
            request.TenantUsername = username;

            var result = _validator.Validate(request);

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupRequest.TenantUsername) &&
                error.ErrorMessage == expectedMessage);
        }

        [Fact]
        public void Should_Fail_When_TenantUsernameExceedsMaximumLength()
        {
            var request = CreateValidRequest();
            request.TenantUsername = new string('u', 101);

            var result = _validator.Validate(request);

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupRequest.TenantUsername) &&
                error.ErrorMessage == "Tenant Username cannot exceed 100 characters.");
        }

        [Theory]
        [InlineData("", "Password is required.")]
        [InlineData("short", "Password must be at least 12 characters long.")]
        public void Should_Fail_When_PasswordIsInvalid(string password, string expectedMessage)
        {
            var request = CreateValidRequest();
            request.Password = password;
            request.ConfirmPassword = password;

            var result = _validator.Validate(request);

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupRequest.Password) &&
                error.ErrorMessage == expectedMessage);
        }

        [Fact]
        public void Should_Fail_When_PasswordExceedsMaximumLength()
        {
            var request = CreateValidRequest();
            request.Password = new string('P', 129);
            request.ConfirmPassword = request.Password;

            var result = _validator.Validate(request);

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupRequest.Password) &&
                error.ErrorMessage == "Password cannot exceed 128 characters.");
        }

        [Theory]
        [InlineData("", "Confirm Password is required.")]
        [InlineData("DifferentPassword123", "Passwords do not match.")]
        public void Should_Fail_When_ConfirmPasswordIsInvalid(string confirmPassword, string expectedMessage)
        {
            var request = CreateValidRequest();
            request.ConfirmPassword = confirmPassword;

            var result = _validator.Validate(request);

            result.Errors.Should().Contain(error =>
                error.PropertyName == nameof(TenantSetupRequest.ConfirmPassword) &&
                error.ErrorMessage == expectedMessage);
        }
    }
}
