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
                // Log but don't rethrow — Hangfire would retry a failed job automatically,
                // overlapping with the next 5-minute recurring run.
                logger.LogError(ex, "LowStockCheckJob failed");
            }
        }
    }
}
