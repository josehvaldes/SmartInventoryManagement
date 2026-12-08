using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Contracts.Responses
{
    public class TenantRequestResponse
    {
        public Guid Id { get; set; }
        public string InvitationCode { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        
        public IReadOnlyList<Link> Links { get; set; } = new List<Link>();
    }
}
