using System.Text.Json;

namespace SmartInventory.Provisioning.API.Authorization
{
    /// <summary>
    /// Maps the API policy names to the UI capability names. Loaded from <c>src/config/featuremapping.json</c>,
    /// which the build copies next to the application.
    /// </summary>
    public sealed class FeatureMapping
    {
        public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "config", "featuremapping.json");

        public IReadOnlyDictionary<string, string[]> CapabilitiesByPolicy { get; }

        private FeatureMapping(IReadOnlyDictionary<string, string[]> capabilitiesByPolicy)
        {
            CapabilitiesByPolicy = capabilitiesByPolicy;
        }

        public static FeatureMapping Load(string path)
        {
            if (!File.Exists(path))
            {
                throw new InvalidOperationException($"The feature mapping file '{path}' does not exist.");
            }
            return Parse(File.ReadAllText(path));
        }

        public static FeatureMapping Parse(string json)
        {
            Dictionary<string, string[]?>? mapping;
            try
            {
                mapping = JsonSerializer.Deserialize<Dictionary<string, string[]?>>(json);
            }
            catch (JsonException exception)
            {
                throw new InvalidOperationException("The feature mapping is not valid JSON, or a policy is not mapped to a list of capabilities.", exception);
            }

            if (mapping is null)
            {
                throw new InvalidOperationException("The feature mapping is empty.");
            }

            var validated = new Dictionary<string, string[]>();
            foreach (var (policy, capabilities) in mapping)
            {
                if (!ProvisioningPolicies.RolesByPolicy.ContainsKey(policy))
                {
                    throw new InvalidOperationException($"The feature mapping names the policy '{policy}', which does not exist.");
                }
                if (capabilities is null || capabilities.Any(string.IsNullOrWhiteSpace))
                {
                    throw new InvalidOperationException($"The feature mapping has a missing capability name for the policy '{policy}'.");
                }
                validated[policy] = capabilities;
            }
            return new FeatureMapping(validated);
        }
    }
}
