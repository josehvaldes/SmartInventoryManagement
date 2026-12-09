using SmartInventory.Domain.Enums;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.UpdateTenantRequestStatus
{
    /// <summary>
    /// Administrator decision on a tenant request: accept (<see cref="TenantRequestStatus.Invited"/>)
    /// or reject (<see cref="TenantRequestStatus.Rejected"/>). User and system transitions use their own commands.
    /// </summary>
    public sealed record UpdateTenantRequestStatusCommand(Guid Id, TenantRequestStatus Status, string? Reason)
        : ICommand<TenantRequestDto>;
}
