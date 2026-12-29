using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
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
    public class LoginCommandHandler(IAuthDbContext db,
        IJwtTokenService jwt,
        IPasswordHasher<User> hasher,
        ITenantContext tenantContext,
        ILogger<LoginCommandHandler> logger)
    : ICommandHandler<LoginCommand, LoginResponse>
    {
        public async Task<LoginResponse> Handle(LoginCommand cmd, CancellationToken ct)
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == cmd.Username, ct);

            if (user == null || hasher.VerifyHashedPassword(user, user.PasswordHash, cmd.Password) == PasswordVerificationResult.Failed)
            {
                logger.LogWarning("Failed login attempt for username: {Username}", cmd.Username);
                throw new UnauthorizedAccessException("Invalid credentials");
            }

            // Same message as a wrong password, so the caller cannot tell that the account exists.
            if (!user.IsActive)
            {
                logger.LogWarning("Login attempt of the inactive user {UserId}", user.Id);
                throw new UnauthorizedAccessException("Invalid credentials");
            }

            var tenantMembership = await db.TenantMemberships.AsNoTracking()
                .Include(tm => tm.Tenant)
                .FirstOrDefaultAsync(tm => tm.UserId == user.Id && tm.TenantId == tenantContext.ResolvedTenantId, ct);
            if (tenantMembership == null || !tenantMembership.IsActive || tenantMembership.Tenant.Status != TenantStatus.Active)
            {
                throw new TenantException(TenantErrorCodes.AccessDenied, $"User {user.Id} has no active membership in tenant {tenantContext.ResolvedTenantId}.", StatusCodes.Status403Forbidden);
            }

            var accessToken = jwt.GenerateAccessToken(user, tenantMembership);
            var (refreshTokenValue, refreshTokenExpiry) = jwt.GenerateRefreshToken();

            db.RefreshTokens.Add(RefreshToken.Issue(
                Hash.ComputeSha256Hash(refreshTokenValue), user.Id, tenantMembership.TenantId, refreshTokenExpiry));

            return new LoginResponse(accessToken, user.Username, jwt.AccessTokenExpirySeconds)
            {
                RawRefreshToken = refreshTokenValue,
                RefreshTokenExpiry = refreshTokenExpiry
            };
        }
    }
}
