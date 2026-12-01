using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Contracts
{
    public record Link(string Href, string Rel, string Method);
}
