using FluentAssertions;
using NSubstitute;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.CreateTenantRequest;
using SmartInventory.UnitTests.Common;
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
            var tenants = MockDbSetHelper.CreateMockDbSet(new List<Tenant>());
            var tenantRequests = MockDbSetHelper.CreateMockDbSet(new List<TenantRequest>());
            _context.Tenants.Returns(tenants);
            _context.TenantRequests.Returns(tenantRequests);
            _validator = new CreateTenantRequestCommandValidator(_context);
        }

        public static CreateTenantRequestCommand CreateValidTenantRequestCommand()
        {
            return new CreateTenantRequestCommand("Test Tenant", "test-tenant", "John Doe", "test@example.com", "+1234567890");
        }

        public static IEnumerable<object[]> InvalidRequests()
        {
            var validRequest = CreateValidTenantRequestCommand();

            yield return new object[] { validRequest with { Name = string.Empty }, nameof(CreateTenantRequestCommand.Name), "Tenant name is required." };
            yield return new object[] { validRequest with { Name = new string('N', 101) }, nameof(CreateTenantRequestCommand.Name), "Tenant name cannot exceed 100 characters." };
            yield return new object[] { validRequest with { Slug = string.Empty }, nameof(CreateTenantRequestCommand.Slug), "Slug is required." };
            yield return new object[] { validRequest with { Slug = new string('a', 51) }, nameof(CreateTenantRequestCommand.Slug), "Slug cannot exceed 50 characters." };
            yield return new object[] { validRequest with { OwnerEmail = string.Empty }, nameof(CreateTenantRequestCommand.OwnerEmail), "Owner email is required." };
            yield return new object[] { validRequest with { OwnerEmail = "not-an-email" }, nameof(CreateTenantRequestCommand.OwnerEmail), "Invalid email format." };
            yield return new object[] { validRequest with { OwnerName = string.Empty }, nameof(CreateTenantRequestCommand.OwnerName), "Owner name is required." };
            yield return new object[] { validRequest with { OwnerName = new string('N', 101) }, nameof(CreateTenantRequestCommand.OwnerName), "Owner name cannot exceed 100 characters." };
        }

        [Fact]
        public async Task Validate_ValidRequestWithUniqueSlug_ReturnsNoErrors()
        {
            var request = CreateValidTenantRequestCommand();

            var result = await _validator.ValidateAsync(request, TestContext.Current.CancellationToken);

            result.IsValid.Should().BeTrue();
        }

        [Fact]
        public async Task Validate_ValuesAtMaximumLengths_ReturnsNoErrors()
        {
            var request = CreateValidTenantRequestCommand() with
            {
                Name = new string('N', 100),
                Slug = new string('a', 50),
                OwnerName = new string('N', 100)
            };

            var result = await _validator.ValidateAsync(request, TestContext.Current.CancellationToken);

            result.IsValid.Should().BeTrue();
        }

        [Theory]
        [MemberData(nameof(InvalidRequests))]
        public async Task Validate_InvalidValue_ReturnsExpectedError(
            CreateTenantRequestCommand request,
            string propertyName,
            string expectedMessage)
        {
            var result = await _validator.ValidateAsync(request, TestContext.Current.CancellationToken);

            result.Errors.Should().ContainSingle(error =>
                error.PropertyName == propertyName && error.ErrorMessage == expectedMessage);
        }
    }
}
