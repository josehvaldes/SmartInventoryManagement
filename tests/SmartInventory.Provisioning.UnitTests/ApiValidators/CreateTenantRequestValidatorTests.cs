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
        [Fact]
        public void Validate_ValidRequest_ReturnsNoErrors()
        {
            // Arrange
            var request = CreateValidRequest();
            // Act
            var result = _validator.Validate(request);
            // Assert
            Assert.True(result.IsValid);
        }
    }
}
