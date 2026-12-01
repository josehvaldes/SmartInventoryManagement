using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.CreateTenantRequest
{
    public sealed class CreateTenantRequestCommandHandler(IAuthDbContext db) : ICommandHandler<CreateTenantRequestCommand, CreateTenantRequestResult>
    {
        public async Task<CreateTenantRequestResult> Handle(CreateTenantRequestCommand command, CancellationToken cancellationToken)
        {

            var tenantRequest = TenantRequest.Create(
                command.Name,
                command.Slug,
                command.OwnerName,
                command.OwnerEmail,
                command.PhoneNumber
                );
            db.TenantRequests.Add(tenantRequest);

            return new CreateTenantRequestResult(tenantRequest.Id, tenantRequest.InvitationCode, tenantRequest.Status.ToString());
        }
    }
}
