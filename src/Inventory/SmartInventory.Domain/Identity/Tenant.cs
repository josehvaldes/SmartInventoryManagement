using SmartInventory.Domain.Entities;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Exceptions;


namespace SmartInventory.Domain.Identity
{
    public class Tenant: BaseEntity
    {
        private static readonly IReadOnlyDictionary<TenantStatus, TenantStatus[]> AllowedTransitions =
            new Dictionary<TenantStatus, TenantStatus[]>
            {
                [TenantStatus.Provisioning] = [TenantStatus.Active, TenantStatus.Suspended],
                [TenantStatus.Active] = [TenantStatus.Suspended],
                [TenantStatus.Suspended] = [TenantStatus.Active],
            };

        public Guid Id { get; private set; }
        public string Name { get; private set; } = string.Empty;          // display name, max 200
        public string Slug { get; private set; } = string.Empty;          // URL-safe Identifier, globally unique, max 50
        public TenantStatus Status { get; private set; } // Active | Suspended | Provisioning
        public DateTime CreatedAt { get; private set; }
        public DateTime? UpdatedAt { get; private set; }

        private Tenant()
        {
        }

        public static Tenant Create(string name, string slug)
        {
            var tenant = new Tenant
            {
                Id = Guid.NewGuid(),
                Name = name,
                Slug = slug,
                Status = TenantStatus.Provisioning,
                CreatedAt = DateTime.UtcNow
            };

            return tenant;
        }

        public static bool CanTransition(TenantStatus from, TenantStatus to) =>
            AllowedTransitions.TryGetValue(from, out var allowed) && allowed.Contains(to);


        public void UpdateStatus(TenantStatus to)
        {
            if (Status == to)
            {
                return;
            }

            if (!CanTransition(Status, to))
            {
                throw new InvalidTenantStatusTransitionException(Id, Status, to);
            }

            Status = to;
            UpdatedAt = DateTime.UtcNow;
        }
    }
}
