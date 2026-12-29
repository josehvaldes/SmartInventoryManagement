using SmartInventory.Domain.Identity;
using SmartInventory.Provisioning.Application.Features.TenantSetup.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantSetup
{
    /// <summary>
    /// The steps that every tenant setup shares; the handlers differ only in where the owner's account comes from.
    /// It does not save: the UnitOfWork behavior does.
    /// </summary>
    public interface ITenantSetupService
    {
        /// <summary>Loads the request of an accepted invitation and checks that its setup is still pending.</summary>
        Task<TenantRequest> LoadRequestAsync(string code, CancellationToken cancellationToken);

        Task EnsureSlugAvailableAsync(TenantRequest tenantRequest, CancellationToken cancellationToken);

        /// <summary>Creates the active tenant and the owner's Admin membership, and completes the request. The owner is only read.</summary>
        Task<TenantSetupDto> CompleteSetupAsync(TenantRequest tenantRequest, User owner);
    }
}
