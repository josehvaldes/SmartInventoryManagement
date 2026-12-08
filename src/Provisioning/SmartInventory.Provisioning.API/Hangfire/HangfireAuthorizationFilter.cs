using Hangfire.Dashboard;

namespace SmartInventory.Provisioning.API.Hangfire
{
    public class HangfireAuthorizationFilter : IDashboardAuthorizationFilter
    {
        public bool Authorize(DashboardContext context)
        {
            var httpContext = context.GetHttpContext();

            // Allow only authenticated users 
            return httpContext.User.Identity?.IsAuthenticated == true;
            // define roles later if needed using httpContext.User.IsInRole("Admin")
        }
    }
}
