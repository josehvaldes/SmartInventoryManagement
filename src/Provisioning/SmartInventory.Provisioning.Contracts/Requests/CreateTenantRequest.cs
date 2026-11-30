using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Contracts.Requests
{
    public class CreateTenantRequest
    {
        public string OwnerName { get; set; } = string.Empty;
        public string OwnerEmail { get; set; } = string.Empty;
        public string TenantName { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
    }
}
