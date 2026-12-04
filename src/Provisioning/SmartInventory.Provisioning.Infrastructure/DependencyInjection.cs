using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Infrastructure.Data.Cache;
using SmartInventory.Provisioning.Infrastructure.JobSchedulers;
using StackExchange.Redis;
using System.Reflection;

namespace SmartInventory.Provisioning.Infrastructure
{
    public static class DependencyInjection
    {

        public static IServiceCollection AddInfrastructure(
                this IServiceCollection services,
                IConfiguration config)
        {
            services.AddSingleton<IConnectionMultiplexer>(sp =>
            {
                var config = sp.GetRequiredService<IConfiguration>();
                var connectionString = config.GetConnectionString("redis") ?? string.Empty;
                return ConnectionMultiplexer.Connect(connectionString);
            });

            services.AddSingleton<ICacheService, GarnetCacheService>();

            //Add the job scheduler service
            services.AddSingleton<IJobScheduler, StandardJobScheduler>();

            var isOpenApiGeneration = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
            if (!isOpenApiGeneration)
            {
                services.AddHangfireClient(config);
            }   

            return services;
        }


        public static IServiceCollection AddHangfireClient(this IServiceCollection services, IConfiguration config)
        {
            services.AddHangfire(configuration => configuration
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSqlServerStorage(config.GetConnectionString("SmartInventoryDb")));

            return services;
        }

    }
}
