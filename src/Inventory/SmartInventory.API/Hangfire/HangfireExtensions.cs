
using Hangfire;

namespace SmartInventory.API.Hangfire
{
    public static class HangfireExtensions
    {
        public static void ConfigureHangfireDashboard(this IApplicationBuilder app) 
        {
            app.UseHangfireDashboard("/hangfire", new DashboardOptions
            {
                Authorization = new[] { new HangfireAuthorizationFilter() }
            });
        }
    }
}
