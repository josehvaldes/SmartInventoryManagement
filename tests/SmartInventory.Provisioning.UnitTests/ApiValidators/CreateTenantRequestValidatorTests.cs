using FluentAssertions;
using SmartInventory.Provisioning.API.Validators;
using SmartInventory.Provisioning.Contracts.Requests;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.ApiValidators
{
    public class CreateTenantRequestValidatorTests
    {
        private readonly CreateTenantRequestValidator _validator;

        public CreateTenantRequestValidatorTests()
        {
            _validator = new CreateTenantRequestValidator();
        }

        public static CreateTenantRequest CreateValidRequest()
        {
            return new CreateTenantRequest
            {
                OwnerEmail = "test@example.com",
                OwnerName = "John Doe",
                TenantName = "Test Tenant",
                Slug = "test-tenant",
                PhoneNumber = "+1234567890"
            };
        }

        public static IEnumerable<object[]> InvalidRequests()
        {
            yield return InvalidRequest(nameof(CreateTenantRequest.OwnerName), string.Empty, "Owner name is required.");
            yield return InvalidRequest(nameof(CreateTenantRequest.OwnerName), new string('N', 101), "Owner name cannot exceed 100 characters.");
            yield return InvalidRequest(nameof(CreateTenantRequest.OwnerEmail), string.Empty, "Owner email is required.");
            yield return InvalidRequest(nameof(CreateTenantRequest.OwnerEmail), "not-an-email", "Invalid email format.");
            yield return InvalidRequest(nameof(CreateTenantRequest.TenantName), string.Empty, "Tenant name is required.");
            yield return InvalidRequest(nameof(CreateTenantRequest.TenantName), new string('N', 101), "Tenant name cannot exceed 100 characters.");
            yield return InvalidRequest(nameof(CreateTenantRequest.Slug), string.Empty, "Slug is required.");
            yield return InvalidRequest(nameof(CreateTenantRequest.Slug), new string('a', 51), "Slug cannot exceed 50 characters.");
            yield return InvalidRequest(nameof(CreateTenantRequest.Slug), "Test-tenant", "Slug must be lowercase and can contain hyphens.");
            yield return InvalidRequest(nameof(CreateTenantRequest.Slug), "test-tenant\n", "Slug must be lowercase and can contain hyphens.");
            yield return InvalidRequest(nameof(CreateTenantRequest.PhoneNumber), string.Empty, "Phone number is required.");
            yield return InvalidRequest(nameof(CreateTenantRequest.PhoneNumber), "abc", "Invalid phone number format.");
        }

        [Fact]
        public void Validate_ValidRequest_ReturnsNoErrors()
        {
            var result = _validator.Validate(CreateValidRequest());

            result.IsValid.Should().BeTrue();
        }

        [Fact]
        public void Validate_ValuesAtMaximumLengths_ReturnsNoErrors()
        {
            var request = CreateValidRequest();
            request.OwnerName = new string('N', 100);
            request.TenantName = new string('N', 100);
            request.Slug = new string('a', 50);

            var result = _validator.Validate(request);

            result.IsValid.Should().BeTrue();
        }

        [Theory]
        [MemberData(nameof(InvalidRequests))]
        public void Validate_InvalidValue_ReturnsExpectedError(
            string propertyName,
            CreateTenantRequest request,
            string expectedMessage)
        {
            var result = _validator.Validate(request);

            result.Errors.Should().ContainSingle(error =>
                error.PropertyName == propertyName && error.ErrorMessage == expectedMessage);
        }

        private static object[] InvalidRequest(string propertyName, string value, string expectedMessage)
        {
            var request = CreateValidRequest();
            switch (propertyName)
            {
                case nameof(CreateTenantRequest.OwnerName):
                    request.OwnerName = value;
                    break;
                case nameof(CreateTenantRequest.OwnerEmail):
                    request.OwnerEmail = value;
                    break;
                case nameof(CreateTenantRequest.TenantName):
                    request.TenantName = value;
                    break;
                case nameof(CreateTenantRequest.Slug):
                    request.Slug = value;
                    break;
                case nameof(CreateTenantRequest.PhoneNumber):
                    request.PhoneNumber = value;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(propertyName), propertyName, "Unknown request property.");
            }

            return new object[] { propertyName, request, expectedMessage };
        }
    }
}
