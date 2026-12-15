using Microsoft.AspNetCore.Builder;
using Prometheus;

namespace SmartInventory.Provisioning.Observability
{
    public static class DependencyInjection
    {
        public static void AddPrometheusMapping(this WebApplication app)
        {
            app.UseHttpMetrics();
            // Public so Prometheus can scrape it without a token; restrict it at network level when deployed.
            app.MapMetrics().AllowAnonymous();

            // Accessing AppMetrics here ensures all custom metrics are registered
            // with the Prometheus registry on startup, before the first scrape.
            _ = AppMetrics.AuthenticationErrors;
        }
    }
}
