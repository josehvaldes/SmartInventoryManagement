using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Exceptions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantSetup.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantSetup.Commands
{
    public class TenantSetupCommandHandler(IAuthDbContext db,
        IPasswordHasher<User> hasher,
        ITenantSetupService tenantSetup) : ICommandHandler<TenantSetupCommand, TenantSetupDto>
    {
        public async Task<TenantSetupDto> Handle(TenantSetupCommand command, CancellationToken cancellationToken)
        {
            var tenantRequest = await tenantSetup.LoadRequestAsync(command.Code, cancellationToken);

            await tenantSetup.EnsureSlugAvailableAsync(tenantRequest, cancellationToken);
            await EnsureAccountAvailableAsync(tenantRequest, command.TenantUsername, cancellationToken);

            var hashedPassword = hasher.HashPassword(null!, command.Password);
            var user = User.CreateActive(command.OwnerName, command.TenantUsername, tenantRequest.OwnerEmail, hashedPassword);
            db.Users.Add(user);

            return await tenantSetup.CompleteSetupAsync(tenantRequest, user);
        }

        private async Task EnsureAccountAvailableAsync(TenantRequest request, string username, CancellationToken ct)
        {
            if (await db.Users.AnyAsync(u => u.Username == username, ct))
                throw new TenantSetupConflictException("username");

            if (await db.Users.AnyAsync(u => u.Email == request.OwnerEmail, ct))
                throw new TenantSetupConflictException("email");
        }
    }
}
