
namespace SmartInventory.Provisioning.Application.Common.Exceptions
{
    public class TenantSetupConflictException : Exception
    {
        /// <summary>What conflicts, never its value: slug, username or email (already used), or status (the setup is already completed).</summary>
        public string Property { get; }

        public TenantSetupConflictException(string property) : base($"A conflict occurred with the property: {property}")
        {
            Property = property;
        }
    }
}
