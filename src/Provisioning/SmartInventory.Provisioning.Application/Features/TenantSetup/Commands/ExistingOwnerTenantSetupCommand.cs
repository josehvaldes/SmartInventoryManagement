using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantSetup.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantSetup.Commands
{
    /// <summary>Sets up a tenant for an owner who already has an account. The password is the current one of that account.</summary>
    public sealed record ExistingOwnerTenantSetupCommand(string Code, string Password)
        : ICommand<TenantSetupDto>, ISensitiveRequest;
}
