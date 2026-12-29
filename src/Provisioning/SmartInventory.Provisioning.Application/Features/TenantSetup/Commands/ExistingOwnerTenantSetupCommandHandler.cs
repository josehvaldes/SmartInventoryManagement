using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Exceptions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantSetup.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantSetup.Commands
{
    // The invitation code can be forwarded, so the owner also proves the account with its password (Feature 0006).
    public sealed class ExistingOwnerTenantSetupCommandHandler(
        IAuthDbContext db,
        IPasswordHasher<User> hasher,
        ITenantSetupService tenantSetup) : ICommandHandler<ExistingOwnerTenantSetupCommand, TenantSetupDto>
    {
        public async Task<TenantSetupDto> Handle(ExistingOwnerTenantSetupCommand command, CancellationToken cancellationToken)
        {
            var tenantRequest = await tenantSetup.LoadRequestAsync(command.Code, cancellationToken);

            // Not tracked: this flow never changes the existing user.
            var owner = await db.Users.AsNoTracking()
                .FirstOrDefaultAsync(user => user.Email == tenantRequest.OwnerEmail, cancellationToken)
                ?? throw new TenantSetupConflictException("email");

            // SuccessRehashNeeded is a success, and the hash stays as it is.
            var verification = hasher.VerifyHashedPassword(owner, owner.PasswordHash, command.Password);
            if (verification == PasswordVerificationResult.Failed || !owner.IsActive)
            {
                // One message for both cases, so the caller cannot tell them apart.
                throw new UnauthorizedAccessException("The account could not be verified with this password.");
            }

            await tenantSetup.EnsureSlugAvailableAsync(tenantRequest, cancellationToken);

            return await tenantSetup.CompleteSetupAsync(tenantRequest, owner);
        }
    }
}
