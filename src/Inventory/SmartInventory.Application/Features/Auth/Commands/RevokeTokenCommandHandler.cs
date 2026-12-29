using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Identity.Abstractions.Security;

namespace SmartInventory.Application.Features.Auth.Commands
{
    public class RevokeTokenCommandHandler(
        IAuthDbContext db,
        ILogger<RevokeTokenCommandHandler> logger)
        : IRequestHandler<RevokeTokenCommand, Unit>
    {
        public async Task<Unit> Handle(RevokeTokenCommand cmd, CancellationToken ct)
        {
            var tokenHash = Hash.ComputeSha256Hash(cmd.RefreshToken);
            var token = await db.RefreshTokens
                .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, ct);

            if (token is null || token.IsRevoked)
            {
                logger.LogWarning("Revoke attempted on unknown or already-revoked token.");
                // Return silently — do not reveal token existence to the caller
                return Unit.Value;
            }

            token.Revoke();

            logger.LogInformation("Refresh token revoked for user {UserId}.", token.UserId);
            return Unit.Value;
        }
    }
}
