using Mapster;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Cache;
using SmartInventory.Provisioning.Application.Common.Exceptions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.UpdateTenantRequestStatus
{
    // No transition rules here: TenantRequest.UpdateStatus owns them. The UnitOfWork behavior saves.
    public sealed class UpdateTenantRequestStatusCommandHandler(
        IAuthDbContext db,
        ICurrentUserService currentUser,
        ICacheKeyFactory cacheKeyFactory,
        ICacheService cache) : ICommandHandler<UpdateTenantRequestStatusCommand, TenantRequestDto>
    {
        public async Task<TenantRequestDto> Handle(UpdateTenantRequestStatusCommand command, CancellationToken cancellationToken)
        {
            var tenantRequest = await db.TenantRequests
                .FirstOrDefaultAsync(tr => tr.Id == command.Id, cancellationToken)
                ?? throw EntityNotFoundException.For<TenantRequest>(command.Id);

            // The decider always comes from the token, never from the request body.
            var userId = currentUser.UserId;
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new UnauthorizedAccessException("The authenticated user has no object id claim.");
            }
            var decider = new TenantRequestDecider(userId, string.IsNullOrWhiteSpace(currentUser.UserName) ? userId : currentUser.UserName);

            tenantRequest.UpdateStatus(command.Status, decider, command.Reason);

            // GetTenantRequestByIdQuery caches this request.
            await cache.RemoveAsync(cacheKeyFactory.ById<TenantRequestDto>(tenantRequest.Id));

            return tenantRequest.Adapt<TenantRequestDto>();
        }
    }
}
