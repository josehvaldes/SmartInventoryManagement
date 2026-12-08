
namespace SmartInventory.Provisioning.Application.Common.Jobs
{
    public interface IProvisionTenantRequestJob : IJob
    {
        static string IJob.QueueName => JobQueues.Provisioning;
    }
}
