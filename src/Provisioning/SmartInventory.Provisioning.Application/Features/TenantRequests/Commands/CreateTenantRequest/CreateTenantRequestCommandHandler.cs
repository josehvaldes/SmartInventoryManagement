using Mapster;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.CreateTenantRequest
{
    public sealed class CreateTenantRequestCommandHandler(IAuthDbContext db) : ICommandHandler<CreateTenantRequestCommand, TenantRequestDto>
    {
        public Task<TenantRequestDto> Handle(CreateTenantRequestCommand command, CancellationToken cancellationToken)
        {
            var tenantRequest = TenantRequest.Create(
                command.Name,
                command.Slug,
                command.OwnerName,
                command.OwnerEmail,
                command.PhoneNumber
                );
            db.TenantRequests.Add(tenantRequest);

            return Task.FromResult(tenantRequest.Adapt<TenantRequestDto>());
        }
    }
}
