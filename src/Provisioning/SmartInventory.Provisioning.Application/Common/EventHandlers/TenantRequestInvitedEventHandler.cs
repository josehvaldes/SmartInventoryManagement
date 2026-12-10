using MediatR;
using Microsoft.Extensions.Logging;
using SmartInventory.Domain.Events;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Jobs;

namespace SmartInventory.Provisioning.Application.Common.EventHandlers
{
    // Domain events are published after SaveChangesAsync, so the job sees the committed request.
    // The invitation is created by the job, not here: anything added to the context now would never be saved.
    public class TenantRequestInvitedEventHandler(
        ILogger<TenantRequestInvitedEventHandler> logger,
        IJobScheduler jobScheduler)
        : INotificationHandler<TenantRequestInvitedEvent>
    {
        public Task Handle(TenantRequestInvitedEvent notification, CancellationToken cancellationToken)
        {
            var tenantRequest = notification.TenantRequest;
            logger.LogInformation("Tenant request {TenantRequestId} accepted by {DecidedBy}; enqueuing the invitation job",
                tenantRequest.Id, tenantRequest.DecidedBy);

            jobScheduler.EnqueueJob<IInviteTenantRequestJob>(tenantRequest.Id);
            return Task.CompletedTask;
        }
    }
}
