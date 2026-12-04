using Hangfire;
using Microsoft.Extensions.Hosting;
using SmartInventory.Infrastructure.BackgroundJobs;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Infrastructure.HostedServices
{
    public sealed class HangfireJobRegistrationService(IRecurringJobManager recurringJobs) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            recurringJobs.AddOrUpdate<LowStockCheckJob>(
                LowStockCheckJob.Key,
                job => job.ExecuteAsync(CancellationToken.None),
                Cron.MinuteInterval(5));

            recurringJobs.AddOrUpdate<ExpiredRefreshTokenCleanupJob>(
                ExpiredRefreshTokenCleanupJob.Key,
                job => job.ExecuteAsync(CancellationToken.None),
                Cron.Daily(3));

            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
