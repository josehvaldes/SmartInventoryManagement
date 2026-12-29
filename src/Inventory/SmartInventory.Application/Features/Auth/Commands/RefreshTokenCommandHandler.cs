using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartInventory.Application.Common.Exceptions;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Tenants;
using SmartInventory.Contracts.Responses.Auth;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Identity.Abstractions.Security;

namespace SmartInventory.Application.Features.Auth.Commands
{
    public class RefreshTokenCommandHandler(
        IAuthDbContext db,
        IJwtTokenService jwt,
        ITenantContext tenantContext,
        ILogger<RefreshTokenCommandHandler> logger)
        : ICommandHandler<RefreshTokenCommand, LoginResponse>
    {
        public async Task<LoginResponse> Handle(RefreshTokenCommand cmd, CancellationToken ct)
        {
            var tokenHash = Hash.ComputeSha256Hash(cmd.RefreshToken);
            var existing = await db.RefreshTokens
                .Include(rt => rt.User)
                .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, ct);

            if (existing is null || existing.ExpiresAt <= DateTime.UtcNow)
            {
                logger.LogWarning("Unknown or expired refresh token used.");
                throw new UnauthorizedAccessException("Invalid or expired refresh token.");
            }

            if (existing.IsRevoked)
            {
                // A revoked token was presented — this indicates a replay attack or token theft.
                // Revoke every token in the family (all tokens descended from the same root)
                // to force the legitimate user to re-authenticate.
                await RevokeTokenFamilyAsync(existing.UserId, ct);
                logger.LogWarning(
                    "Refresh token reuse detected for user {UserId}. Entire token family revoked.",
                    existing.UserId);
                throw new UnauthorizedAccessException("Token reuse detected. Please log in again.");
            }

            if (!existing.User.IsActive)
            {
                logger.LogWarning("Refresh attempt of the inactive user {UserId}.", existing.UserId);
                throw new UnauthorizedAccessException("Invalid or expired refresh token.");
            }

            var tenantMembership = await db.TenantMemberships.AsNoTracking()
                .Include(tm => tm.Tenant)
                .FirstOrDefaultAsync(tm => tm.UserId == existing.UserId && tm.TenantId == tenantContext.ResolvedTenantId, ct);

            if (tenantMembership == null || !tenantMembership.IsActive || tenantMembership.Tenant.Status != TenantStatus.Active)
            {
                throw new TenantException(TenantErrorCodes.AccessDenied, $"User {existing.User.Id} has no active membership in tenant {tenantContext.ResolvedTenantId}.", StatusCodes.Status403Forbidden);
            }

            var newAccessToken = jwt.GenerateAccessToken(existing.User, tenantMembership);
            var (newRefreshTokenValue, newRefreshTokenExpiry) = jwt.GenerateRefreshToken();

            // Rotate: revoke the old token and issue a new one (refresh token rotation)
            db.RefreshTokens.Add(existing.Rotate(Hash.ComputeSha256Hash(newRefreshTokenValue), newRefreshTokenExpiry));

            return new LoginResponse(newAccessToken, existing.User.Username, jwt.AccessTokenExpirySeconds)
            {
                RawRefreshToken = newRefreshTokenValue,
                RefreshTokenExpiry = newRefreshTokenExpiry
            };
        }

        // Revokes all active tokens belonging to the user — used when a reuse attack is detected.
        // Targets only non-expired tokens to keep the UPDATE set small.
        private async Task RevokeTokenFamilyAsync(Guid userId, CancellationToken ct)
        {
            var activeTokens = await db.RefreshTokens
                .Where(rt => rt.UserId == userId && !rt.IsRevoked && rt.ExpiresAt > DateTime.UtcNow)
                .ToListAsync(ct);

            foreach (var t in activeTokens)
                t.Revoke();
        }
    }
}
