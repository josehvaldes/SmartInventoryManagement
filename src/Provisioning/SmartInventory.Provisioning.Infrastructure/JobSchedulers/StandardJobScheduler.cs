using Hangfire;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Jobs;

namespace SmartInventory.Provisioning.Infrastructure.JobSchedulers
{
    public class StandardJobScheduler(IBackgroundJobClient backgroundJobClient) : IJobScheduler
    {
        public void EnqueueJob<TJob>(Guid jobId) where TJob : IJob
        {
            backgroundJobClient.Enqueue<TJob>(TJob.QueueName, job => job.ExecuteAsync(jobId));
        }

        public void ScheduleJob<TJob>(Guid jobId, TimeSpan delay) where TJob : IJob
        {
            backgroundJobClient.Schedule<TJob>(TJob.QueueName, job => job.ExecuteAsync(jobId), delay);
        }
    }
}
