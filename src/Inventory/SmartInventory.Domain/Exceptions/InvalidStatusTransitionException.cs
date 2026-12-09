using SmartInventory.Domain.Enums;

namespace SmartInventory.Domain.Exceptions
{
    public class InvalidStatusTransitionException : Exception
    {
        public Guid EntityId { get; }
        public TenantRequestStatus CurrentStatus { get; }
        public TenantRequestStatus RequestedStatus { get; }

        public InvalidStatusTransitionException(Guid entityId, TenantRequestStatus currentStatus, TenantRequestStatus requestedStatus)
            : base($"Tenant request {entityId} cannot transition from {currentStatus} to {requestedStatus}.")
        {
            EntityId = entityId;
            CurrentStatus = currentStatus;
            RequestedStatus = requestedStatus;
        }
    }
}
