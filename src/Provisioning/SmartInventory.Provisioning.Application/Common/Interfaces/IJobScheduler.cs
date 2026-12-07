
using SmartInventory.Provisioning.Application.Common.Jobs;

namespace SmartInventory.Provisioning.Application.Common.Interfaces
{
    public interface IJobScheduler
    {
        void EnqueueJob<TJob>(Guid jobId) where TJob : IJob;
        void ScheduleJob<TJob>(Guid jobId, TimeSpan delay) where TJob : IJob;

    }
}
