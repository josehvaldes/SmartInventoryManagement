
namespace SmartInventory.Provisioning.Application.Common.Exceptions
{
    public class TenantSetupConflictException : Exception
    {
        public TenantSetupConflictException(string property) : base($"A conflict occurred with the property: {property}")
        {

        }
    }
}
