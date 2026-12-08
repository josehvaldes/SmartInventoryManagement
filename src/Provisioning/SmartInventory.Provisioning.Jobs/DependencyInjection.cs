using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartInventory.Provisioning.Application.Common.Jobs;

namespace SmartInventory.Provisioning.Jobs
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddProvisioningJobs(this IServiceCollection services, IConfiguration config)
        { 
            services.AddScoped<IProvisionTenantRequestJob, ProvisionTenantRequestJob>();

            return services;
        }
    }
}
