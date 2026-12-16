namespace SmartInventory.Provisioning.API.Settings
{
    /// <summary>Requests allowed per minute and client IP.</summary>
    public class RateLimitingSettings
    {
        public const string SectionName = "RateLimiting";
        public int GlobalPermitLimit { get; set; } = 100;
        public int WriteOperationsPermitLimit { get; set; } = 20;
        public int AuthEndpointsPermitLimit { get; set; } = 5;
    }
}
