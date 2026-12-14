namespace SmartInventory.Provisioning.API.Endpoints
{
    public static class HealthEndpoints
    {

        public static void MapHealthEndpoints(this IEndpointRouteBuilder app) 
        {
            app.MapGet("/", () =>"Server is running").RequireAuthorization();
            app.MapHealthChecks("/healthz").RequireAuthorization();
            app.MapGet("/health", () => "Healthy").AllowAnonymous();

            app.MapOpenApi();// add openapi/v1.json route
        }
    }
}
