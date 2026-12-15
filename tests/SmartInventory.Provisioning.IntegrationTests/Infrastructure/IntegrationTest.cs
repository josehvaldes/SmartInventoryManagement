using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Identity.Infrastructure.Data.Context;
using System.Net.Http.Headers;
using Xunit;

namespace SmartInventory.Provisioning.IntegrationTests.Infrastructure
{
    public abstract class IntegrationTest(IntegrationTestFixture fixture) : IAsyncLifetime
    {
        protected IntegrationTestFixture Fixture => fixture;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        protected readonly HttpClient Client = fixture.Client;

        // SqlConnection.ConnectionString drops the password once the connection is opened, so use this instead.
        protected string ConnectionString => fixture.ConnectionString;
        protected string RedisConnectionString => fixture.RedisConnectionString;

        protected AuthDbContext CreateAuthDbContext()
        {
            var options = new DbContextOptionsBuilder<AuthDbContext>()
                .UseSqlServer(ConnectionString)
                .Options;
            return new AuthDbContext(options);
        }

        protected void AddDefaultAuthorizationHeader()
        {
            Client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", TestAuthHandler.DefaultToken);
        }

        /// <summary>Authenticates as the test user with exactly these roles; none means authenticated without any role.</summary>
        protected void AddAuthorizationHeaderWithRoles(params string[] roles)
        {
            Client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", TestAuthHandler.TokenWithRoles(roles));
        }

        public async ValueTask InitializeAsync() 
        {
            using var connection = new SqlConnection(fixture.ConnectionString);
            await connection.OpenAsync();
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;

            command.CommandText = @"
    SET QUOTED_IDENTIFIER ON;

    DECLARE @sql NVARCHAR(MAX);

    -- Disable all foreign key constraints
    DECLARE @disableSql NVARCHAR(MAX) = N'';

    SELECT @disableSql +=
        N'ALTER TABLE ' +
        QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' +
        QUOTENAME(t.name) +
        N' NOCHECK CONSTRAINT ALL;'
    from sys.tables t join sys.schemas s on t.schema_id = s.schema_id
        where s.name <> 'HangFire' AND t.name <> '__EFMigrationsHistory';

    EXEC sp_executesql @disableSql;


    -- Delete all rows
    DECLARE @deleteSql NVARCHAR(MAX) = N'';

    SELECT @deleteSql +=
        N'DELETE FROM ' +
        QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' +
        QUOTENAME(t.name) + N';'
    from sys.tables t join sys.schemas s on t.schema_id = s.schema_id
        where s.name <> 'HangFire' AND t.name <> '__EFMigrationsHistory';


    EXEC sp_executesql @deleteSql;


    -- Re-enable and validate constraints
    DECLARE @enableSql NVARCHAR(MAX) = N'';

    SELECT @enableSql +=
        N'ALTER TABLE ' +
        QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' +
        QUOTENAME(t.name) +
        N' WITH CHECK CHECK CONSTRAINT ALL;'
    from sys.tables t join sys.schemas s on t.schema_id = s.schema_id
        where s.name <> 'HangFire' AND t.name <> '__EFMigrationsHistory';

    EXEC sp_executesql @enableSql;
            ";
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();

            Client.DefaultRequestHeaders.Clear();
            await SeedDataAsync(connection);
        }

        protected abstract Task SeedDataAsync(SqlConnection connection);
    }
}
