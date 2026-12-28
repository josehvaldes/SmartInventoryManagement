
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantSetup.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantSetup.Commands
{
    public sealed record TenantSetupCommand(
        string Code, string OwnerName, string TenantUsername, string Password
        ) : ICommand<TenantSetupDto>, ISensitiveRequest;
}
