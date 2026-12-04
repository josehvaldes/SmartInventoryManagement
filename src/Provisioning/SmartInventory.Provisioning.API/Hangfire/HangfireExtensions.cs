using Hangfire;
using System.Reflection;

namespace SmartInventory.Provisioning.API.Hangfire
{
    public static class HangfireExtensions
    {
        public static void ConfigureHangfireDashboard(this IApplicationBuilder app)
        {
            var isOpenApiGeneration = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
            if (!isOpenApiGeneration)
            {
                app.UseHangfireDashboard("/hangfire", new DashboardOptions
                {
                    Authorization = new[] { new HangfireAuthorizationFilter() }
                });
            }
        }
    }
}