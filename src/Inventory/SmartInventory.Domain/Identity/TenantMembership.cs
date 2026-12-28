using SmartInventory.Domain.Entities;
using SmartInventory.Domain.Enums;


namespace SmartInventory.Domain.Identity
{
    public class TenantMembership : BaseEntity
    {
        public Guid Id { get; private set; }
        public Guid TenantId { get; private set; }
        public Guid UserId { get; private set; }
        public TenantRole Role { get; private set; }  // Admin | Manager | Member
        public DateTime JoinedAt { get; private set; }
        public bool IsActive { get; private set; }

        // Navigation properties
        public Tenant Tenant { get; private set; } = null!;

        public User User { get; private set; } = null!;

        private TenantMembership()
        {
        }

        public static TenantMembership Create(Guid tenantId, Guid userId, TenantRole role)
        {
            if (tenantId == Guid.Empty)
            {
                throw new ArgumentException("A tenant id is required.", nameof(tenantId));
            }
            if (userId == Guid.Empty)
            {
                throw new ArgumentException("A user id is required.", nameof(userId));
            }
            return new TenantMembership
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                UserId = userId,
                Role = role,
                JoinedAt = DateTime.UtcNow,
                IsActive = true
            };
        }
    }
}
