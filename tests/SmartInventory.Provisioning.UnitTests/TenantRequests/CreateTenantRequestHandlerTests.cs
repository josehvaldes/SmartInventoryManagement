using FluentAssertions;
using NSubstitute;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.CreateTenantRequest;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.TenantRequests
{
    public class CreateTenantRequestHandlerTests
    {
        private readonly IAuthDbContext _db;
        public CreateTenantRequestHandlerTests()
        {
            _db = Substitute.For<IAuthDbContext>();
            
        }

        [Fact]
        public async Task Handle_ValidRequest_ReturnsTenantRequestResponse()
        {
            // Arrange
            var request = new CreateTenantRequestCommand(
                "Test Tenant", "test-tenant", "John Doe", "test@test.com", "1234567890"
                );

            var handler = new CreateTenantRequestCommandHandler(_db);
            var result = await handler.Handle(request, CancellationToken.None);
            result.Id.Should().NotBeEmpty();
            // The invitation code is generated only when the request is accepted (Feature 0001).
            result.InvitationCode.Should().BeEmpty();
        }

    }
}
