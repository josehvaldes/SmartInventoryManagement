using SmartInventory.Provisioning.API.Authorization;

namespace SmartInventory.Provisioning.API.Endpoints
{
    public static class HealthEndpoints
    {

        public static void MapHealthEndpoints(this IEndpointRouteBuilder app) 
        {
            app.MapGet("/", () =>"Server is running").AllowAnonymous();
            app.MapHealthChecks("/healthz").RequireAuthorization(ProvisioningPolicies.CanAccessApiHealth);
            app.MapGet("/health", () => "Healthy").RequireAuthorization(ProvisioningPolicies.CanAccessApiHealth);

            app.MapOpenApi();// add openapi/v1.json route
        }
    }
}
