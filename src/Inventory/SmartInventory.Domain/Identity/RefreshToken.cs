namespace SmartInventory.Domain.Identity
{
    /// <summary>
    /// A refresh token of the Inventory API. Only the hash is stored: the raw value exists only in the cookie of the user.
    /// Every token that rotates from the same login shares its <see cref="FamilyId"/> and its <see cref="TenantId"/>.
    /// </summary>
    public class RefreshToken
    {
        public Guid Id { get; private set; }
        public string TokenHash { get; private set; } = string.Empty;
        public Guid UserId { get; private set; }
        public Guid TenantId { get; private set; }
        public Guid FamilyId { get; private set; }
        public DateTime ExpiresAt { get; private set; }
        public DateTime CreatedAt { get; private set; }
        public bool IsRevoked { get; private set; }
        public string? ReplacedByTokenHash { get; private set; }

        // Navigation properties
        public User User { get; private set; } = null!;

        private RefreshToken()
        {
        }

        /// <summary>Creates the first token of a login, which starts a new family.</summary>
        public static RefreshToken Issue(string tokenHash, Guid userId, Guid tenantId, DateTime expiresAt)
        {
            if (userId == Guid.Empty)
            {
                throw new ArgumentException("A user id is required.", nameof(userId));
            }
            if (tenantId == Guid.Empty)
            {
                throw new ArgumentException("A tenant id is required.", nameof(tenantId));
            }

            return Create(tokenHash, userId, tenantId, Guid.NewGuid(), expiresAt);
        }

        /// <summary>Revokes this token and returns the one that replaces it, for the same user, tenant and family.</summary>
        public RefreshToken Rotate(string newTokenHash, DateTime expiresAt)
        {
            if (IsRevoked)
            {
                throw new InvalidOperationException($"Refresh token {Id} is revoked and cannot be rotated.");
            }

            var replacement = Create(newTokenHash, UserId, TenantId, FamilyId, expiresAt);
            Revoke();
            ReplacedByTokenHash = newTokenHash;
            return replacement;
        }

        public void Revoke() => IsRevoked = true;

        private static RefreshToken Create(string tokenHash, Guid userId, Guid tenantId, Guid familyId, DateTime expiresAt)
        {
            if (string.IsNullOrWhiteSpace(tokenHash))
            {
                throw new ArgumentException("A token hash is required.", nameof(tokenHash));
            }

            return new RefreshToken
            {
                Id = Guid.NewGuid(),
                TokenHash = tokenHash,
                UserId = userId,
                TenantId = tenantId,
                FamilyId = familyId,
                ExpiresAt = expiresAt,
                CreatedAt = DateTime.UtcNow
            };
        }
    }
}
