using MediatR;
using Microsoft.Extensions.Logging;
using SmartInventory.Domain.Events;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Jobs;


namespace SmartInventory.Provisioning.Application.Common.EventHandlers
{
    public class TenantRequestCreatedEventHandler(ILogger<TenantRequestCreatedEventHandler> _logger,
        IJobScheduler jobScheduler) : INotificationHandler<TenantRequestCreatedEvent>
    {
        public async Task Handle(TenantRequestCreatedEvent notification, CancellationToken cancellationToken)
        {
            var tenant = notification.TenantRequest;
            _logger.LogInformation("Tenant request created: {TenantId}", tenant.Id);
            jobScheduler.EnqueueJob<IProvisionTenantRequestJob>(tenant.Id.ToString());
        }
    }
}
