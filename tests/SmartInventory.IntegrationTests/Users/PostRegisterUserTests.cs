using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Application.Common.Tenants;
using SmartInventory.Contracts.Requests.Users;
using SmartInventory.Contracts.Responses.Users;
using SmartInventory.Domain.Entities;
using SmartInventory.Domain.Enums;
using SmartInventory.IntegrationTests.Infrastructure;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace SmartInventory.IntegrationTests.Users
{
    [Collection("Integration")]
    public class PostRegisterUserTests(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {
        private readonly string _registerUserEndpoint = "/api/v1/users";

        private RegisterTenantUserRequest CreateValidRegisterTenantUserRequest(TenantRole role)
        {
            var suffix = Guid.NewGuid().ToString("N");
            var newUserRequest = new RegisterTenantUserRequest()
            {
                Name = "New User",
                Username = $"newuser.{suffix}",
                Email = $"{suffix}@example.com",
                Password = "SecurePassword123!",
                Role = role.ToString()
            };
            
            return newUserRequest;
        }

        private async Task<HttpResponseMessage> LoginAsync(string username, string password, string slug)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/session")
            {
                Content = JsonContent.Create(new { Username = username, Password = password })
            };
            request.Headers.Add("X-Tenant-Slug", slug);
            return await Client.SendAsync(request, CancellationToken.None);
        }

        private async Task<HttpResponseMessage> RegisterAsync(RegisterTenantUserRequest newUserRequest)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _registerUserEndpoint)
            {
                Content = JsonContent.Create(newUserRequest)
            };
            // TestAuthHandler authenticates the seeded legacy-tenant admin for protected endpoints.
            request.Headers.Authorization = new("Bearer", "test");
            request.Headers.Add("X-Tenant-Slug", "legacy-tenant");
            return await Client.SendAsync(request, TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task Should_CreateUserWhoCanLogIn_When_TenantAdminRegistersMember()
        {
            var newUserRequest = CreateValidRegisterTenantUserRequest(TenantRole.Member);
            using var response = await RegisterAsync(newUserRequest);
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            var tenantUserResponse = await response.Content.ReadFromJsonAsync<TenantUserResponse>(cancellationToken: TestContext.Current.CancellationToken);
            tenantUserResponse.Should().NotBeNull();
            tenantUserResponse.Username.Should().Be(newUserRequest.Username);
            tenantUserResponse.Email.Should().Be(newUserRequest.Email);
            tenantUserResponse.Role.Should().Be(newUserRequest.Role);
            await using var context = CreateAuthDbContext();
            var user = await context.Users.SingleOrDefaultAsync(u => u.Username == newUserRequest.Username, TestContext.Current.CancellationToken);
            user.Should().NotBeNull();
            var membership = await context.TenantMemberships.SingleAsync(
                tm => tm.UserId == user!.Id && tm.TenantId == SystemTenants.LegacyTenantId,
                TestContext.Current.CancellationToken);
            membership.Role.Should().Be(TenantRole.Member);
            membership.IsActive.Should().BeTrue();

            using var loginResponse = await LoginAsync(newUserRequest.Username, newUserRequest.Password, "legacy-tenant");
            loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            using var document = await loginResponse.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: TestContext.Current.CancellationToken);
            document.Should().NotBeNull();
            var token = document!.RootElement.GetProperty("accessToken").GetString();
            token.Should().NotBeNullOrWhiteSpace();
            var claims = new JwtSecurityTokenHandler().ReadJwtToken(token).Claims;
            claims.Single(claim => claim.Type == TenantConstants.TenantRoleClaimType).Value.Should().Be(nameof(TenantRole.Member));
            claims.Single(claim => claim.Type == TenantConstants.TenantIdClaimType).Value.Should().Be(SystemTenants.LegacyTenantId.ToString());
        }

        [Fact]
        public async Task Should_ReturnAccessDenied_When_RegisteredMemberLogsInToAnotherTenant()
        {
            var tenantB = await AddTenantAsync();

            var newUserRequest = CreateValidRegisterTenantUserRequest(TenantRole.Member);
            using var registration = await RegisterAsync(newUserRequest);
            registration.StatusCode.Should().Be(HttpStatusCode.Created);

            using var response = await LoginAsync(newUserRequest.Username, newUserRequest.Password, tenantB.Slug);
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: TestContext.Current.CancellationToken);
            document.Should().NotBeNull();
            document!.RootElement.GetProperty("errorCode").GetString().Should().Be(TenantErrorCodes.AccessDenied);
        }

        [Fact]
        public async Task Should_ReturnConflictWithoutAddingMembership_When_EmailBelongsToAnotherTenant()
        {
            var tenantB = await AddTenantAsync();
            var existingUser = await AddUserAsync(TenantRole.Member, tenantB.Id);

            var newUserRequest = CreateValidRegisterTenantUserRequest(TenantRole.Member);
            newUserRequest.Email = existingUser.Email;
            using var response = await RegisterAsync(newUserRequest);

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: TestContext.Current.CancellationToken);
            document.Should().NotBeNull();
            document!.RootElement.GetProperty("field").GetString().Should().Be("email");
            document.RootElement.GetRawText().Should().NotContain(existingUser.Email);

            await using var verification = CreateAuthDbContext();
            (await verification.Users.AnyAsync(u => u.Username == newUserRequest.Username, TestContext.Current.CancellationToken)).Should().BeFalse();
            (await verification.TenantMemberships.AnyAsync(
                tm => tm.UserId == existingUser.Id && tm.TenantId == SystemTenants.LegacyTenantId,
                TestContext.Current.CancellationToken)).Should().BeFalse();
            (await verification.TenantMemberships.AnyAsync(
                tm => tm.UserId == existingUser.Id && tm.TenantId == tenantB.Id && tm.IsActive,
                TestContext.Current.CancellationToken)).Should().BeTrue();
        }
    }
}
