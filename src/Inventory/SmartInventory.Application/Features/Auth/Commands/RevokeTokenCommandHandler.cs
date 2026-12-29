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

            if (token is null)
            {
                logger.LogWarning("Revoke attempted on an unknown token.");
                // Return silently — do not reveal token existence to the caller
                return Unit.Value;
            }

            if (token.IsRevoked)
            {
                // The refresh response was lost, or someone else rotated a stolen token and holds the active one.
                logger.LogWarning(
                    "Revoke with an already revoked token for user {UserId}, family {FamilyId}.",
                    token.UserId, token.FamilyId);
            }

            // The whole family, so the session ends even when the caller holds an old token.
            await db.RevokeFamilyAsync(token.FamilyId, ct);

            logger.LogInformation("Session revoked for user {UserId}, family {FamilyId}.", token.UserId, token.FamilyId);
            return Unit.Value;
        }
    }
}
