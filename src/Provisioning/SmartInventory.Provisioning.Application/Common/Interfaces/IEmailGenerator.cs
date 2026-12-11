using SmartInventory.Domain.Identity;
using SmartInventory.Provisioning.Application.Common.Models;

namespace SmartInventory.Provisioning.Application.Common.Interfaces
{
    public interface IEmailGenerator
    {
        EmailMessage GenerateTenantInvitation(TenantRequest tenantRequest, string activationUrl, DateTime expiresAt);
    }
}
