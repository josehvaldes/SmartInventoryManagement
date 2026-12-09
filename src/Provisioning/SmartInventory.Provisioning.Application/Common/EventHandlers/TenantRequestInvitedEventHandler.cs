using MediatR;
using Microsoft.Extensions.Logging;
using SmartInventory.Domain.Events;

namespace SmartInventory.Provisioning.Application.Common.EventHandlers
{
    // Only logs for now. Feature 0002 (invite tenant owner) will enqueue the invitation job here.
    public class TenantRequestInvitedEventHandler(ILogger<TenantRequestInvitedEventHandler> logger)
        : INotificationHandler<TenantRequestInvitedEvent>
    {
        public Task Handle(TenantRequestInvitedEvent notification, CancellationToken cancellationToken)
        {
            var tenantRequest = notification.TenantRequest;
            logger.LogInformation("Tenant request {TenantRequestId} accepted by {DecidedBy}; status is now {Status}",
                tenantRequest.Id, tenantRequest.DecidedBy, tenantRequest.Status);
            return Task.CompletedTask;
        }
    }
}
