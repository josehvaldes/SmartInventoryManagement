using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Cache;
using SmartInventory.Provisioning.Application.Common.Exceptions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Security;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;
using SmartInventory.Provisioning.Application.Features.TenantSetup.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantSetup
{
    public sealed class TenantSetupService(
        IAuthDbContext db,
        ICacheKeyFactory cacheKeyFactory,
        ICacheService cache) : ITenantSetupService
    {
        public async Task<TenantRequest> LoadRequestAsync(string code, CancellationToken cancellationToken)
        {
            var codeHash = Hash.ComputeSha256Hash(code);

            // The message never contains the code.
            var tenantRequest = await db.TenantRequests
                .Include(request => request.Invitation)
                .FirstOrDefaultAsync(request => request.Invitation != null && request.Invitation.InvitationCodeHash == codeHash, cancellationToken)
                ?? throw new EntityNotFoundException("The Invitation code not found.");

            tenantRequest.Invitation!.ValidateAcceptedInvitation();

            // Before the slug check: after a completed setup the tenant exists, and the owner would be told that the slug is taken.
            if (!TenantRequest.CanTransition(tenantRequest.Status, TenantRequestStatus.Completed))
            {
                throw new TenantSetupConflictException("status");
            }

            return tenantRequest;
        }

        public async Task EnsureSlugAvailableAsync(TenantRequest tenantRequest, CancellationToken cancellationToken)
        {
            if (await db.Tenants.AnyAsync(tenant => tenant.Slug == tenantRequest.Slug, cancellationToken))
            {
                throw new TenantSetupConflictException("slug");
            }
        }

        public async Task<TenantSetupDto> CompleteSetupAsync(TenantRequest tenantRequest, User owner)
        {
            var tenant = Tenant.Create(tenantRequest.TenantName, tenantRequest.Slug);
            var membership = TenantMembership.Create(tenant.Id, owner.Id, TenantRole.Admin);

            tenantRequest.Complete(tenant.Id);

            //tenant provisioning has one step, so we can mark it as completed here. If there were multiple steps, we would need to track the progress of each step and only mark it as completed when all steps are done.
            tenant.UpdateStatus(TenantStatus.Active);

            db.Tenants.Add(tenant);
            db.TenantMemberships.Add(membership);

            // GetTenantRequestByIdQuery caches this request, and its status has changed.
            await cache.RemoveAsync(cacheKeyFactory.ById<TenantRequestDto>(tenantRequest.Id));

            return new TenantSetupDto
            {
                TenantId = tenant.Id,
                UserId = owner.Id,
                Role = membership.Role,
                TenantStatus = tenant.Status,
                TenantRequestStatus = tenantRequest.Status,
                TenantName = tenant.Name,
                TenantSlug = tenant.Slug,
                TenantUsername = owner.Username,
                TenantOwnerEmail = owner.Email
            };
        }
    }
}
