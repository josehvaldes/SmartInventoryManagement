using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartInventory.Application.Common.Cache;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Domain.Identity;
using SmartInventory.Infrastructure.Auth;
using SmartInventory.Infrastructure.Data.Cache;
using SmartInventory.Infrastructure.Extensions;
using SmartInventory.Infrastructure.HostedServices;
using SmartInventory.Infrastructure.Settings;
using StackExchange.Redis;
using System.Reflection;

namespace SmartInventory.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services, 
            IConfiguration config)
        {
            // Register DbContexts and expose them as interfaces for handlers to inject
            services.AddInventoryDbContext(config);

            services.AddSingleton<ICacheService, GarnetCacheService>();
                        
            services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

            services.AddSingleton<IConnectionMultiplexer>(sp =>
            {
                var config = sp.GetRequiredService<IConfiguration>();
                var connectionString = config.GetConnectionString("redis") ?? string.Empty;
                return ConnectionMultiplexer.Connect(connectionString);
            });

            services.Configure<JwtSettings>(config.GetSection("JwtSettings"));

            services.AddScoped<IJwtTokenService, JwtTokenService>();

            services.AddHangfireClient(config);
            
            var isOpenApiGeneration = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
            if (!isOpenApiGeneration)
            {
                services.AddHangfireServerHost();
                services.AddHostedService<HangfireJobRegistrationService>();
            }
            
            return services;
        }

        public static IServiceCollection AddHangfireClient(this IServiceCollection services, IConfiguration config)
        {
            services.AddHangfire((serviceProvider, configuration) =>
            {
                var config = serviceProvider.GetRequiredService<IConfiguration>();
                var connectionString = config.GetConnectionString("HangfireDb");

                if (string.IsNullOrWhiteSpace(connectionString))
                {
                    throw new InvalidOperationException(
                        "Connection string 'HangfireDb' is missing or empty.");
                }

                configuration
                    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                    .UseSimpleAssemblyNameTypeSerializer()
                    .UseRecommendedSerializerSettings()
                    .UseSqlServerStorage(connectionString);
            });

            return services;
        }

        public static IServiceCollection AddHangfireServerHost(this IServiceCollection services)
        {
            // Register on Hangfire server to process background jobs
            services.AddHangfireServer(options => {
                options.WorkerCount = Environment.ProcessorCount * 2;
                options.Queues = new[] { "inventory-jobs", "notifications-jobs", "default" };
            });

            return services;
        }

    }
}
