using SmartInventory.Domain.Identity;

namespace SmartInventory.Domain.Events
{
    public class TenantRequestInvitedEvent : IDomainEvent
    {
        public TenantRequest TenantRequest { get; }
        public TenantRequestInvitedEvent(TenantRequest tenantRequest)
        {
            TenantRequest = tenantRequest;
        }
    }
}
