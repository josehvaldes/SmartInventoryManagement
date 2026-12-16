using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartInventory.Identity.Infrastructure.Data.Context;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.IntegrationTests.Infrastructure
{
    public class ProvisioningWebApplicationFactory(string connectionString, string redisConnectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                var authOptionsDescriptor = services.SingleOrDefault(
                    d => d.ServiceType == typeof(DbContextOptions<AuthDbContext>));
                if (authOptionsDescriptor is not null)
                {
                    services.Remove(authOptionsDescriptor);
                }
                services.AddDbContext<AuthDbContext>(options =>
                {
                    options.UseSqlServer(connectionString);
                });

            });


            builder.UseEnvironment("Testing");

            builder.ConfigureAppConfiguration((context, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:HangfireDb"] = connectionString,
                    ["ConnectionStrings:SmartInventoryDb"] = connectionString,                    
                    ["ConnectionStrings:Redis"] = redisConnectionString,
                    // All the tests share one client IP: over a limit, requests are queued until the next window.
                    ["RateLimiting:Global:PermitLimit"] = "10000",
                    ["RateLimiting:WriteOperations:PermitLimit"] = "10000",
                    ["RateLimiting:AuthEndpoints:PermitLimit"] = "1000",
                });
            });

            builder.ConfigureServices(services =>
            {
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                    TestAuthHandler.SchemeName, _ => { })
                ;
            });
        }
    }
}
