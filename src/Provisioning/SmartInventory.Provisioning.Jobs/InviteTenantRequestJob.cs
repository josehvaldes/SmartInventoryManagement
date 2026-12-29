using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartInventory.Domain.Enums;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Identity.Abstractions.Security;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Jobs;
using SmartInventory.Provisioning.Application.Common.Security;
using SmartInventory.Provisioning.Jobs.Settings;

namespace SmartInventory.Provisioning.Jobs
{
    // Creates the owner's invitation and sends the invitation email (Feature 0002).
    public class InviteTenantRequestJob(
        ILogger<InviteTenantRequestJob> logger,
        IAuthDbContext db,
        IEmailGenerator emailGenerator,
        IEmailSender emailSender,
        IOptions<TenantInvitationSettings> settings,
        TimeProvider timeProvider) : IInviteTenantRequestJob
    {
        public async Task ExecuteAsync(Guid instanceId)
        {
            var tenantRequest = await db.TenantRequests
                .Include(request => request.Invitation)
                .FirstOrDefaultAsync(request => request.Id == instanceId);

            if (tenantRequest is null)
            {
                logger.LogWarning("Tenant request {TenantRequestId} not found; no invitation sent.", instanceId);
                return;
            }
            if (tenantRequest.Status != TenantRequestStatus.Invited)
            {
                logger.LogInformation("Tenant request {TenantRequestId} is {Status}; no invitation sent.", instanceId, tenantRequest.Status);
                return;
            }
            if (tenantRequest.Invitation is not null)
            {
                // Retries skip: one invitation per request.
                logger.LogInformation("Tenant request {TenantRequestId} already has invitation {InvitationId}; skipping.",
                    instanceId, tenantRequest.Invitation.Id);
                return;
            }

            var code = InvitationCode.Generate();
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            var invitation = tenantRequest.CreateInvitation(
                Hash.ComputeSha256Hash(code), utcNow, TimeSpan.FromDays(settings.Value.TimeToLiveDays));
            // Added explicitly: the key is already set, so change detection alone would treat it as an existing row.
            db.TenantInvitations.Add(invitation);

            var message = emailGenerator.GenerateTenantInvitation(tenantRequest, BuildActivationUrl(code), invitation.ExpiresAt);

            // Send, then save: if saving fails, the retry sends a new working link.
            // Saving first would make a failed send permanent, because the retry skips requests that have an invitation.
            await emailSender.SendAsync(message, CancellationToken.None);
            await db.SaveChangesAsync(CancellationToken.None);

            logger.LogInformation("Invitation {InvitationId} sent for tenant request {TenantRequestId}; expires at {ExpiresAt:O}.",
                invitation.Id, instanceId, invitation.ExpiresAt);
        }

        private string BuildActivationUrl(string code) =>
            $"{settings.Value.RedirectUrl.TrimEnd('/')}/provisioning?code={Uri.EscapeDataString(code)}";
    }
}
