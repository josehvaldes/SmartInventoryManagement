using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Infrastructure.Settings;

namespace SmartInventory.Infrastructure.BackgroundJobs
{
    /// <summary>
    /// Purges refresh tokens that are both expired/revoked AND outside the reuse-detection
    /// window (30 days past expiry). Keeping tokens until this window elapses allows the
    /// system to detect and respond to replay attacks even after the token has expired.
    /// </summary>
    [Queue("inventory-jobs")]
    public sealed class ExpiredRefreshTokenCleanupJob(
        IAuthDbContext db,
        ILogger<ExpiredRefreshTokenCleanupJob> logger,
        IOptions<JwtSettings> opts) 
    {
        public static readonly string Key = "expired-refresh-token-cleanup";

        [DisableConcurrentExecution(timeoutInSeconds: 300)]
        public async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("ExpiredRefreshTokenCleanupJob started at {Time}", DateTimeOffset.UtcNow);
            try
            {
                var cutoff = DateTime.UtcNow - TimeSpan.FromDays(opts.Value.RefreshTokenRetentionDays);

                // OR iterate each tenant and delete tokens for that tenant, if we want to avoid a single long-running query across all tenants.
                var deleted = await db.RefreshTokens
                    .Where(rt => rt.ExpiresAt <= cutoff)
                    .ExecuteDeleteAsync(cancellationToken);

                logger.LogInformation(
                    "ExpiredRefreshTokenCleanupJob deleted {Count} token(s) older than {Cutoff:O}.",
                    deleted, cutoff);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "ExpiredRefreshTokenCleanupJob failed.");
            }
        }
    }
}
