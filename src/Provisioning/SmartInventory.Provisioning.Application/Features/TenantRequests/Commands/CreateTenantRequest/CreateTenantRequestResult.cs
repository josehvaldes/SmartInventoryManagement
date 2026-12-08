using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.CreateTenantRequest
{
    public sealed record CreateTenantRequestResult(Guid Id, string InvitationCode, string Status);
}
