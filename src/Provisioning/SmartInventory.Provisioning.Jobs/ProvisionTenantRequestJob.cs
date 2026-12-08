using Microsoft.Extensions.Logging;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Jobs;

namespace SmartInventory.Provisioning.Jobs
{
    public class ProvisionTenantRequestJob(ILogger<ProvisionTenantRequestJob> logger,
        IAuthDbContext db) : IProvisionTenantRequestJob
    {
        public async Task ExecuteAsync(Guid instanceId)
        {
            logger.LogInformation("Executing ProvisionTenantRequestJob with InstanceId: {InstanceId}", instanceId);
            
            var entity = await db.TenantRequests.FindAsync(instanceId);
            if (entity == null)
            {
                logger.LogWarning("TenantRequest with Id {InstanceId} not found.", instanceId);
                return;
            }
            logger.LogInformation("Provisioning tenant request for Id: {InstanceId}, TenantName: {TenantName} is under construction", instanceId, entity.TenantName);
        }
    }
}
