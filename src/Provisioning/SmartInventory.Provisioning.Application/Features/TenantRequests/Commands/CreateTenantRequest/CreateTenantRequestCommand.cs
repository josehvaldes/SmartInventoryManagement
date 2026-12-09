using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.CreateTenantRequest
{
    public sealed record CreateTenantRequestCommand(string Name, string Slug, string OwnerName, string OwnerEmail, string PhoneNumber) : ICommand<TenantRequestDto>
    {
    }
}
