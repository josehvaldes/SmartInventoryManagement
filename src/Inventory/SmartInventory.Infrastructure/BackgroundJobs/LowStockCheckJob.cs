using Hangfire;
using Microsoft.Extensions.Logging;

namespace SmartInventory.Infrastructure.BackgroundJobs
{
    [Queue("inventory-jobs")]
    public sealed class LowStockCheckJob(
        //IApplicationDbContext db,
        ILogger<LowStockCheckJob> logger)
    {
        public static readonly string Key = "low-stock-check";
        [DisableConcurrentExecution(timeoutInSeconds: 60 * 5)] // Prevent concurrent execution for 5 minutes
        public async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("LowStockCheckJob started at {Time}", DateTimeOffset.UtcNow);
            try
            {
                logger.LogInformation("LowStockCheckJob completed at {Time}", DateTimeOffset.UtcNow);
            }
            catch (Exception ex)
            {
                // Log but don't rethrow — Quartz will mark the trigger as failed if we throw,
                // which can block future executions depending on the misfire policy.
                logger.LogError(ex, "LowStockCheckJob failed");
            }
        }
    }
}
