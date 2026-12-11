using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Events;
using SmartInventory.Domain.Identity;
using SmartInventory.Provisioning.Application.Common.EventHandlers;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Jobs;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.EventHandlers
{
    public class TenantRequestInvitedEventHandlerTests
    {
        [Fact]
        public async Task Should_EnqueueInvitationJobWithRequestId_When_RequestIsInvited()
        {
            var jobScheduler = Substitute.For<IJobScheduler>();
            var handler = new TenantRequestInvitedEventHandler(NullLogger<TenantRequestInvitedEventHandler>.Instance, jobScheduler);
            var request = TenantRequest.Create("Test Tenant", "test-tenant", "John Doe", "john@test.com", "1234567890");
            request.UpdateStatus(TenantRequestStatus.Invited, new TenantRequestDecider("admin-oid", "admin@contoso.com"));

            await handler.Handle(new TenantRequestInvitedEvent(request), CancellationToken.None);

            jobScheduler.Received(1).EnqueueJob<IInviteTenantRequestJob>(request.Id);
            jobScheduler.DidNotReceive().EnqueueJob<IProvisionTenantRequestJob>(Arg.Any<Guid>());
        }
    }
}
