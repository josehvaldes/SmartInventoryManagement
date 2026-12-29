using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Cache;
using SmartInventory.Provisioning.Application.Common.Exceptions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Security;
using SmartInventory.Provisioning.Application.Features.TenantInvitations.DTO;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantInvitations.Commands.AcceptTenantInvitation
{
    // No acceptance rules here: TenantRequest.AcceptInvitation owns them. The UnitOfWork behavior saves.
    // An expired invitation is a result, not an exception, so the Expired status is saved.
    public sealed class AcceptTenantInvitationCommandHandler(
        IAuthDbContext db,
        ICacheKeyFactory cacheKeyFactory,
        ICacheService cache,
        TimeProvider timeProvider) : ICommandHandler<AcceptTenantInvitationCommand, AcceptTenantInvitationResultDto>
    {
        public async Task<AcceptTenantInvitationResultDto> Handle(AcceptTenantInvitationCommand command, CancellationToken cancellationToken)
        {
            var codeHash = Hash.ComputeSha256Hash(command.Code);

            // The message never contains the code.
            var tenantRequest = await db.TenantRequests
                .Include(request => request.Invitation)
                .FirstOrDefaultAsync(request => request.Invitation != null && request.Invitation.InvitationCodeHash == codeHash, cancellationToken)
                ?? throw new EntityNotFoundException("The invitation was not found.");

            var result = tenantRequest.AcceptInvitation(timeProvider.GetUtcNow().UtcDateTime);

            // GetTenantRequestByIdQuery caches this request, and its status may have changed.
            await cache.RemoveAsync(cacheKeyFactory.ById<TenantRequestDto>(tenantRequest.Id));

            // Only a caller with a valid code gets here, so this does not let anonymous callers look up emails.
            var ownerHasAccount = await db.Users.AnyAsync(user => user.Email == tenantRequest.OwnerEmail, cancellationToken);

            return new AcceptTenantInvitationResultDto
            {
                TenantRequestId = tenantRequest.Id,
                Status = tenantRequest.Status.ToString(),
                Result = result,
                TenantName = tenantRequest.TenantName,
                Slug = tenantRequest.Slug,
                OwnerName = tenantRequest.OwnerName,
                OwnerEmail = tenantRequest.OwnerEmail,
                OwnerHasAccount = ownerHasAccount,
            };
        }
    }
}
