using Microsoft.EntityFrameworkCore;
using SmartInventory.Identity.Abstractions.Persistence;

namespace SmartInventory.Application.Features.Auth.Commands
{
    internal static class RefreshTokenFamily
    {
        /// <summary>
        /// Revokes the active tokens of one session: every token that rotated from the same login.
        /// It does not save, so the calling handler must return normally and let the unit of work do it.
        /// </summary>
        public static async Task RevokeFamilyAsync(this IAuthDbContext db, Guid familyId, CancellationToken ct)
        {
            var activeTokens = await db.RefreshTokens
                .Where(rt => rt.FamilyId == familyId && !rt.IsRevoked)
                .ToListAsync(ct);

            foreach (var token in activeTokens)
                token.Revoke();
        }
    }
}
