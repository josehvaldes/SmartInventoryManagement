using Microsoft.EntityFrameworkCore;
using SmartInventory.Identity.Infrastructure.Data.Context;
using Hangfire;
using Hangfire.Storage;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Testcontainers.Redis;
using Xunit;

namespace SmartInventory.Provisioning.IntegrationTests.Infrastructure
{
    public sealed class IntegrationTestFixture : IAsyncLifetime
    {
        private readonly MsSqlContainer _database = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU20-ubuntu-22.04")
                .WithDatabase("SmartInventoryDB")
                .Build();

        private readonly RedisContainer _redisContainer = new RedisBuilder("redis:7.2-alpine")
                .Build();

        private ProvisioningWebApplicationFactory _factory = null!;
        public string ConnectionString => _database.GetConnectionString();
        public string RedisConnectionString => _redisContainer.GetConnectionString();

        public IMonitoringApi HangfireMonitoring => _factory.Services.GetRequiredService<JobStorage>().GetMonitoringApi();

        public HttpClient Client { get; private set; } = null!;
        public async ValueTask InitializeAsync() 
        {
            await _database.StartAsync();
            await _redisContainer.StartAsync();

            await InitializeDatabase();
            _factory = new ProvisioningWebApplicationFactory(ConnectionString, RedisConnectionString);
            Client = _factory.CreateClient();
        }

        public async ValueTask DisposeAsync()
        {
            // Cleanup resources if needed
            await _factory.DisposeAsync();
            await _database.StopAsync();
            await _redisContainer.StopAsync();
        }

        private async Task InitializeDatabase() 
        {
            var authOptions = new DbContextOptionsBuilder<AuthDbContext>()
                .UseSqlServer(ConnectionString)
                .Options;
            using (var context = new AuthDbContext(authOptions))
            {
                await context.Database.MigrateAsync();
            }
        }
    }
}
