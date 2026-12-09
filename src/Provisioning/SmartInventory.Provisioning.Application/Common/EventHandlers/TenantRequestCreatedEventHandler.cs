using MediatR;
using Microsoft.Extensions.Logging;
using SmartInventory.Domain.Events;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Jobs;


namespace SmartInventory.Provisioning.Application.Common.EventHandlers
{
    // TODO (Feature 0001, cleanup note): kept as the reference example of how domain events work.
    // It enqueues ProvisionTenantRequestJob for every new request, before any operator decision,
    // which contradicts ADR 0006. It will be removed or replaced later.
    // See docs/features/0001-accept-tenantrequests.md, Decisions 1.7.
    public class TenantRequestCreatedEventHandler(ILogger<TenantRequestCreatedEventHandler> _logger,
        IJobScheduler jobScheduler) : INotificationHandler<TenantRequestCreatedEvent>
    {
        public async Task Handle(TenantRequestCreatedEvent notification, CancellationToken cancellationToken)
        {
            var tenant = notification.TenantRequest;
            _logger.LogInformation("Tenant request created: {TenantId}", tenant.Id);
            jobScheduler.EnqueueJob<IProvisionTenantRequestJob>(tenant.Id);
        }
    }
}
