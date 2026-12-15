using Hangfire;
using SmartInventory.Provisioning.API.Settings;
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
                var config = app.ApplicationServices.GetRequiredService<IConfiguration>();
                var hangfireSettings = config.GetSection(HangfireSettings.SectionName).Get<HangfireSettings>()?? new HangfireSettings();

                app.UseHangfireDashboard(hangfireSettings.DashboardPath, new DashboardOptions
                {
                    // The default synchronous filter allows only local requests: replace it.
                    Authorization = [],
                    AsyncAuthorization = [new HangfireAuthorizationFilter()]
                });
            }
        }
    }
}