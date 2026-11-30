using MediatR.NotificationPublishers;
using SmartInventory.Domain.Enums;

namespace SmartInventory.Domain.Identity
{
    public class ProvisioningOperation
    {
        public Guid Id { get; set; }
        public Guid TenantRequestId { get; set; }
        public ProvisioningOperationStatus Status { get; set; } = ProvisioningOperationStatus.Pending;
        public string ErrorMessage { get; set; } = string.Empty;
        public string FormContent { get; set; } = string.Empty;
    }
}
