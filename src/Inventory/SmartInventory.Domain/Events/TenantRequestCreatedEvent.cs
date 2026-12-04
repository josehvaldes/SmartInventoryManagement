using SmartInventory.Domain.Identity;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Domain.Events
{
    public class TenantRequestCreatedEvent : IDomainEvent
    {
        public TenantRequest TenantRequest { get; }
        public TenantRequestCreatedEvent(TenantRequest tenantRequest)
        {
            TenantRequest = tenantRequest;
        }
    }
}
