using SmartInventory.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Domain.Exceptions
{
    public class InvalidTenantStatusTransitionException : Exception
    {
        public Guid EntityId { get; }
        public TenantStatus CurrentStatus { get; }
        public TenantStatus RequestedStatus { get; }

        public InvalidTenantStatusTransitionException(Guid tenantId, TenantStatus from, TenantStatus to)
            : base($"Invalid status transition from {from} to {to} for tenant {tenantId}.")
        {
            EntityId = tenantId;
            CurrentStatus = from;
            RequestedStatus = to;
        }
    }
}
