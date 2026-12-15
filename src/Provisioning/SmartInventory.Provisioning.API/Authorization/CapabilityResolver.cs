namespace SmartInventory.Provisioning.API.Authorization
{
    public static class CapabilityResolver
    {
        /// <summary>The UI capabilities of the granted policies, sorted and without duplicates. Policies without a mapping are ignored.</summary>
        public static string[] Resolve(IEnumerable<string> grantedPolicies, FeatureMapping mapping) =>
            [.. grantedPolicies
                .SelectMany(policy => mapping.CapabilitiesByPolicy.GetValueOrDefault(policy, []))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
    }
}
