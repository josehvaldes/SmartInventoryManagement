namespace SmartInventory.Provisioning.API.Settings
{
    public class HangfireSettings
    {
        public const string SectionName = "Hangfire";
        public string DashboardPath { get; set; } = "/hangfire";
        public bool UseInternalServer { get; set; } = true;
    }
}
