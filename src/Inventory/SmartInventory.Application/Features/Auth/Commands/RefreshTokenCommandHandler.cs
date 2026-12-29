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
    // The order of the checks matters (docs/features/0007, section 6): reuse goes first, so an expired token or
    // the slug of another tenant does not hide it, and the token is rotated only after every check has passed.
    public class RefreshTokenCommandHandler(
        IAuthDbContext db,
        IJwtTokenService jwt,
        ITenantContext tenantContext,
        ILogger<RefreshTokenCommandHandler> logger)
        : ICommandHandler<RefreshTokenCommand, RefreshTokenResult>
    {
        /// <summary>The same message for every rejected token, so the caller cannot tell the reasons apart.</summary>
        public const string InvalidTokenMessage = "Invalid or expired refresh token.";

        public async Task<RefreshTokenResult> Handle(RefreshTokenCommand cmd, CancellationToken ct)
        {
            var tokenHash = Hash.ComputeSha256Hash(cmd.RefreshToken);
            var existing = await db.RefreshTokens
                .Include(rt => rt.User)
                .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, ct);

            if (existing is null)
            {
                logger.LogWarning("Unknown refresh token used.");
                throw new UnauthorizedAccessException(InvalidTokenMessage);
            }

            if (existing.IsRevoked)
            {
                // A revoked token was presented: a replay attack or a stolen token. The family is revoked, so whoever
                // holds its active token must log in again. Do not throw here: the revocation would not be saved.
                await RevokeFamilyAsync(existing.FamilyId, ct);
                logger.LogWarning(
                    "Refresh token reuse detected for user {UserId}. Token family {FamilyId} revoked.",
                    existing.UserId, existing.FamilyId);
                return RefreshTokenResult.ReuseDetected;
            }

            if (existing.ExpiresAt <= DateTime.UtcNow)
            {
                logger.LogWarning("Expired refresh token used by user {UserId}.", existing.UserId);
                throw new UnauthorizedAccessException(InvalidTokenMessage);
            }

            // The tenant comes from the token. A slug can only be rejected, never obeyed (ADR 0004).
            if (tenantContext.ResolvedTenantId != Guid.Empty && tenantContext.ResolvedTenantId != existing.TenantId)
            {
                throw new TenantException(TenantErrorCodes.Mismatch, $"Requested tenant {tenantContext.ResolvedTenantId} does not match the tenant {existing.TenantId} of the refresh token of user {existing.UserId}.", StatusCodes.Status403Forbidden);
            }

            if (!existing.User.IsActive)
            {
                logger.LogWarning("Refresh attempt of the inactive user {UserId}.", existing.UserId);
                throw new UnauthorizedAccessException(InvalidTokenMessage);
            }

            var tenantMembership = await db.TenantMemberships.AsNoTracking()
                .Include(tm => tm.Tenant)
                .FirstOrDefaultAsync(tm => tm.UserId == existing.UserId && tm.TenantId == existing.TenantId, ct);

            if (tenantMembership == null || !tenantMembership.IsActive || tenantMembership.Tenant.Status != TenantStatus.Active)
            {
                throw new TenantException(TenantErrorCodes.AccessDenied, $"User {existing.UserId} has no active membership in tenant {existing.TenantId}.", StatusCodes.Status403Forbidden);
            }

            var newAccessToken = jwt.GenerateAccessToken(existing.User, tenantMembership);
            var (newRefreshTokenValue, newRefreshTokenExpiry) = jwt.GenerateRefreshToken();

            db.RefreshTokens.Add(existing.Rotate(Hash.ComputeSha256Hash(newRefreshTokenValue), newRefreshTokenExpiry));

            return RefreshTokenResult.Refreshed(new LoginResponse(newAccessToken, existing.User.Username, jwt.AccessTokenExpirySeconds)
            {
                RawRefreshToken = newRefreshTokenValue,
                RefreshTokenExpiry = newRefreshTokenExpiry
            });
        }

        // Only the family, not every session of the user: a second device whose token had been revoked here
        // would count as another reuse on its next refresh and close the session the user has just opened.
        private async Task RevokeFamilyAsync(Guid familyId, CancellationToken ct)
        {
            var activeTokens = await db.RefreshTokens
                .Where(rt => rt.FamilyId == familyId && !rt.IsRevoked)
                .ToListAsync(ct);

            foreach (var token in activeTokens)
                token.Revoke();
        }
    }
}
