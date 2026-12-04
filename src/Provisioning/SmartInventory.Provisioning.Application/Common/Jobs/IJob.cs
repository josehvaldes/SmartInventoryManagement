
namespace SmartInventory.Provisioning.Application.Common.Jobs
{
    public interface IJob
    {
        Task ExecuteAsync(string instanceId);
    }
}
