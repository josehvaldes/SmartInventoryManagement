using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Application.Common.Exceptions;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Features.Users.DTO;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;

namespace SmartInventory.Application.Features.Users.Commands.RegisterTenantUser
{
    public class RegisterTenantUserCommandHandler(IAuthDbContext db,
        IPasswordHasher<User> hasher,
        ITenantContext tenantContext) : ICommandHandler<RegisterTenantUserCommand, TenantUserDto>
    {
        public async Task<TenantUserDto> Handle(RegisterTenantUserCommand command, CancellationToken cancellationToken)
        {
            await EnsureAccountAvailableAsync(command, cancellationToken);

            var user = User.CreateActive(command.Name, command.Username, command.Email, hasher.HashPassword(null!, command.Password));

            // IAuthDbContext is not filtered by tenant, so the tenant is set here, from the validated context.
            var membership = TenantMembership.Create(tenantContext.TenantId, user.Id, command.Role);

            db.Users.Add(user);
            db.TenantMemberships.Add(membership);

            return new TenantUserDto
            {
                UserId = user.Id,
                Name = user.Name,
                Username = user.Username,
                Email = user.Email,
                Role = membership.Role
            };
        }

        // Both are unique in the whole platform, so an account of another tenant also conflicts.
        private async Task EnsureAccountAvailableAsync(RegisterTenantUserCommand command, CancellationToken cancellationToken)
        {
            if (await db.Users.AnyAsync(user => user.Username == command.Username, cancellationToken))
                throw new UserConflictException("username");

            if (await db.Users.AnyAsync(user => user.Email == command.Email, cancellationToken))
                throw new UserConflictException("email");
        }
    }
}
