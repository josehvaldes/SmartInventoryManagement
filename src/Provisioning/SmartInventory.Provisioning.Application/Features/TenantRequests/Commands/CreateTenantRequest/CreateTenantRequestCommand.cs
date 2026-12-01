using SmartInventory.Provisioning.Application.Common.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.CreateTenantRequest
{
    public sealed record CreateTenantRequestCommand(string Name, string Slug, string OwnerName, string OwnerEmail, string PhoneNumber) : ICommand<CreateTenantRequestResult>
    {
    }
}
