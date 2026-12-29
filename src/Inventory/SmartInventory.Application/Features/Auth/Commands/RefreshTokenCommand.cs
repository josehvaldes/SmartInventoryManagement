using SmartInventory.Application.Common.Interfaces;

namespace SmartInventory.Application.Features.Auth.Commands
{
    public record RefreshTokenCommand(string RefreshToken) : ICommand<RefreshTokenResult>, ISensitiveRequest;
}
