using Hangfire;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Jobs;

namespace SmartInventory.Provisioning.Infrastructure.JobSchedulers
{
    public class StandardJobScheduler(IBackgroundJobClient backgroundJobClient) : IJobScheduler
    {
        public void EnqueueJob<TJob>(string jobId) where TJob : IJob
        {
            backgroundJobClient.Enqueue<TJob>(job => job.ExecuteAsync(jobId));
        }

        public void ScheduleJob<TJob>(string jobId, TimeSpan delay) where TJob : IJob
        {
            backgroundJobClient.Schedule<TJob>(job => job.ExecuteAsync(jobId), delay);
        }
    }
}
