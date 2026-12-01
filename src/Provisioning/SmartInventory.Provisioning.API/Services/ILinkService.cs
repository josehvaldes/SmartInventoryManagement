using SmartInventory.Provisioning.Contracts;

namespace SmartInventory.Provisioning.API.Services
{
    public interface ILinkService
    {
        IReadOnlyList<Link> GetTenantRequestLinks(Guid id);
    }
}
