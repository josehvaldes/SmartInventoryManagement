using SmartInventory.Domain.Entities;
using SmartInventory.Domain.Exceptions;

namespace SmartInventory.Domain.Identity
{
    // Invitation sent to the owner of an accepted tenant request (Feature 0002).
    // Only the hash of the invitation code is stored; the raw code exists only in the email.
    public class TenantInvitation : BaseEntity
    {
        public Guid Id { get; private set; }
        public Guid TenantRequestId { get; private set; }
        public string InvitationCodeHash { get; private set; } = string.Empty;
        public DateTime ExpiresAt { get; private set; }
        public DateTime? AcceptedAt { get; private set; }

        // No revoke flow yet: kept for a later feature (resend, cancel).
        public DateTime? RevokedAt { get; private set; }
        public DateTime CreatedAt { get; private set; }

        public bool IsAccepted => AcceptedAt.HasValue;
        public bool IsRevoked => RevokedAt.HasValue;

        private TenantInvitation()
        {
        }

        public static TenantInvitation Create(Guid tenantRequestId, string invitationCodeHash, DateTime utcNow, TimeSpan timeToLive)
        {
            if (tenantRequestId == Guid.Empty)
            {
                throw new ArgumentException("A tenant request id is required.", nameof(tenantRequestId));
            }
            ArgumentException.ThrowIfNullOrWhiteSpace(invitationCodeHash);
            if (timeToLive <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(timeToLive), "The time to live must be positive.");
            }

            return new TenantInvitation
            {
                Id = Guid.NewGuid(),
                TenantRequestId = tenantRequestId,
                InvitationCodeHash = invitationCodeHash,
                CreatedAt = utcNow,
                ExpiresAt = utcNow.Add(timeToLive),
            };
        }

        public bool IsExpired(DateTime utcNow) => utcNow >= ExpiresAt;

        /// <summary>
        /// Marks the invitation as accepted. Accepting an invitation that is already accepted changes nothing.
        /// </summary>
        /// <exception cref="InvalidInvitationStateException">The invitation is revoked or expired.</exception>
        public void Accept(DateTime utcNow)
        {
            if (IsAccepted)
            {
                return;
            }
            if (IsRevoked)
            {
                throw new InvalidInvitationStateException(Id, $"Tenant invitation {Id} is revoked.");
            }
            if (IsExpired(utcNow))
            {
                throw new InvalidInvitationStateException(Id, $"Tenant invitation {Id} expired at {ExpiresAt:O}.");
            }

            AcceptedAt = utcNow;
        }

        public void ValidateAcceptedInvitation() 
        {
            if (!IsAccepted)
            {
                throw new InvalidInvitationStateException(Id, $"The Invitation code {Id} is not accepted.");
            }
        }
    }
}
