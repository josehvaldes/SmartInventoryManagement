using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Queries
{
    public record GetTenantRequestByIdQuery(Guid Id) : IQuery<TenantRequestDto>;
}
