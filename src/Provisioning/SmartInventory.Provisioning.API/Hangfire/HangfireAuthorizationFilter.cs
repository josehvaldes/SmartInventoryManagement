using Hangfire.Dashboard;
using Microsoft.AspNetCore.Authorization;
using SmartInventory.Provisioning.API.Authorization;

namespace SmartInventory.Provisioning.API.Hangfire
{
    /// <summary>The dashboard is middleware, not an endpoint, so the policy has to be evaluated here.</summary>
    public class HangfireAuthorizationFilter : IDashboardAsyncAuthorizationFilter
    {
        public async Task<bool> AuthorizeAsync(DashboardContext context)
        {
            var httpContext = context.GetHttpContext();
            var authorizationService = httpContext.RequestServices.GetRequiredService<IAuthorizationService>();

            var result = await authorizationService.AuthorizeAsync(httpContext.User, ProvisioningPolicies.CanAccessHangfire);
            return result.Succeeded;
        }
    }
}
