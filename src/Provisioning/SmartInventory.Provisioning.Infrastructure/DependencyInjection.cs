using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Infrastructure.Data.Cache;
using StackExchange.Redis;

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

            return services;
        }
    }
}
