using FluentAssertions;
using NSubstitute;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.CreateTenantRequest;
using System;
using System.Collections.Generic;
using System.Text;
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
            result.Should().NotBeEmpty();
        }
    }
}
