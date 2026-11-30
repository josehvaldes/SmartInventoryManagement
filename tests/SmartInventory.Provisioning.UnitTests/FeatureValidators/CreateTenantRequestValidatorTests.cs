using FluentAssertions;
using NSubstitute;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.CreateTenantRequest;
using Xunit;


namespace SmartInventory.Provisioning.UnitTests.FeatureValidators
{
    public class CreateTenantRequestValidatorTests
    {
        private readonly IAuthDbContext _context;
        private readonly CreateTenantRequestCommandValidator _validator;
        public CreateTenantRequestValidatorTests()
        {
            _context = Substitute.For<IAuthDbContext>();
            _validator = new CreateTenantRequestCommandValidator(_context);
        }

        public static CreateTenantRequestCommand CreateValidTenantRequestCommand()
        {
            return new CreateTenantRequestCommand("Test Tenant", "test@example.com", "John Doe", "test-tenant", "+1234567890");
        }

        [Fact]
        public async Task Validate_ValidRequest_ReturnsNoErrors()
        {
            var request = CreateValidTenantRequestCommand();
            
            var result = await _validator.ValidateAsync(request, TestContext.Current.CancellationToken);
            result.IsValid.Should().BeTrue();
        }
    }
}
