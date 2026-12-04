
using SmartInventory.Provisioning.Application.Common.Jobs;

namespace SmartInventory.Provisioning.Application.Common.Interfaces
{
    public interface IJobScheduler
    {
        void EnqueueJob<TJob>(string jobId) where TJob : IJob;
        void ScheduleJob<TJob>(string jobId, TimeSpan delay) where TJob : IJob;

    }
}
