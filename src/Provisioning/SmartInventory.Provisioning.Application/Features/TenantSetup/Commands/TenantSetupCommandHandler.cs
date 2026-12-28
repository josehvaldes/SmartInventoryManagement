using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Exceptions;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Cache;
using SmartInventory.Provisioning.Application.Common.Exceptions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Security;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;
using SmartInventory.Provisioning.Application.Features.TenantSetup.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantSetup.Commands
{
    public class TenantSetupCommandHandler(IAuthDbContext db,
        IPasswordHasher<User> hasher,
        ICacheKeyFactory cacheKeyFactory,
        ICacheService cache) : ICommandHandler<TenantSetupCommand, TenantSetupDto>
    {
        public async Task<TenantSetupDto> Handle(TenantSetupCommand command, CancellationToken cancellationToken)
        {
            var codeHash = Hash.ComputeSha256Hash(command.Code);

            var tenantRequest = await db.TenantRequests.Include(x=> x.Invitation).
                Where(x =>(x.Invitation!=null && x.Invitation.InvitationCodeHash == codeHash))
                .FirstOrDefaultAsync(cancellationToken)?? throw new EntityNotFoundException("The Invitation code not found.");

            var invitation = tenantRequest.Invitation ?? throw new EntityNotFoundException("The Invitation code not found.");
            invitation.ValidateAcceptedInvitation();

            // Before the slug check: after a completed setup the tenant exists, and the owner would be told that the slug is taken.
            if (!TenantRequest.CanTransition(tenantRequest.Status, TenantRequestStatus.Completed))
            {
                throw new TenantSetupConflictException("status");
            }

            await EnsureAvailableAsync(tenantRequest, command.TenantUsername, cancellationToken);

            var hashedPassword = hasher.HashPassword(null!, command.Password);
            var tenant = Tenant.Create(tenantRequest.TenantName, tenantRequest.Slug);
            var user = User.CreateActive(command.OwnerName, command.TenantUsername, tenantRequest.OwnerEmail, hashedPassword);
            var membership = TenantMembership.Create(tenant.Id, user.Id, TenantRole.Admin);

            tenantRequest.Complete(tenant.Id);

            //tenant provisioning has one step, so we can mark it as completed here. If there were multiple steps, we would need to track the progress of each step and only mark it as completed when all steps are done.
            tenant.UpdateStatus(TenantStatus.Active);

            db.Tenants.Add(tenant);
            db.Users.Add(user);
            db.TenantMemberships.Add(membership);

            // GetTenantRequestByIdQuery caches this request, and its status has changed.
            await cache.RemoveAsync(cacheKeyFactory.ById<TenantRequestDto>(tenantRequest.Id));

            return new TenantSetupDto() {
                TenantId = tenant.Id,
                UserId = user.Id,
                Role = membership.Role,
                TenantStatus = tenant.Status,
                TenantRequestStatus = tenantRequest.Status,
                TenantName = tenant.Name,
                TenantSlug = tenant.Slug,
                TenantUsername = user.Username,
                TenantOwnerEmail = user.Email
            };
        }

        private async Task EnsureAvailableAsync(TenantRequest request, string username, CancellationToken ct) 
        {
            if (await db.Tenants.AnyAsync(t => t.Slug == request.Slug, ct))
                throw new TenantSetupConflictException("slug");

            if (await db.Users.AnyAsync(u => u.Username == username, ct))
                throw new TenantSetupConflictException("username");

            if (await db.Users.AnyAsync(u => u.Email == request.OwnerEmail, ct))
                throw new TenantSetupConflictException("email");

        }
    }
}
