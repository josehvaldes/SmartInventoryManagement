using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Features.Users.DTO;
using SmartInventory.Domain.Enums;

namespace SmartInventory.Application.Features.Users.Commands.RegisterTenantUser
{
    /// <summary>Creates a user and adds it to the tenant of the caller, which is never part of the command.</summary>
    public record RegisterTenantUserCommand(
        string Name,
        string Username,
        string Email,
        string Password,
        TenantRole Role
    ) : ICommand<TenantUserDto>, ISensitiveRequest;
}
