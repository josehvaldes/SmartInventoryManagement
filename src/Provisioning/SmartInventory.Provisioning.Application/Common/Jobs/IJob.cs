
namespace SmartInventory.Provisioning.Application.Common.Jobs
{
    public interface IJob
    {
        static abstract string QueueName { get; }
        Task ExecuteAsync(Guid instanceId);
    }
}
