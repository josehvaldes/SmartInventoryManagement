using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Application.Common.Tenants;
using SmartInventory.Domain.Entities;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Security;
using SmartInventory.IntegrationTests.Data;
using SmartInventory.IntegrationTests.Infrastructure;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace SmartInventory.IntegrationTests.Sessions
{
    [Collection("Integration")]
    public class SessionTests(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {
        private const string TwoTenantsPassword = "TwoTenants@123!";
        private User defaultUser = null!;
        private Tenant defaultTenant = null!;
        private TenantMembership defaultMembership = null!;

        protected override async Task SeedDataAsync(SqlConnection connection)
        {
            await using var context = CreateAuthDbContext();
            var users = UserData.LoadUsersFromFile();
            var contextUsers = await context.Users.ToListAsync();
            foreach (var user in users)
            {
                if (!await context.Users.AnyAsync(u => u.Username == user.Username))
                {
                    await context.Users.AddAsync(user);
                }
            }

            var tenants = TenantData.LoadTenantsFromFile();
            foreach (var tenant in tenants)
            {
                if (!await context.Tenants.AnyAsync(t => t.Id == tenant.Id))
                {
                    await context.Tenants.AddAsync(tenant);
                }
            }

            foreach (var membership in TenantData.LoadTenantMembershipsFromFile())
            {
                if (!await context.TenantMemberships.AnyAsync(tm => tm.Id == membership.Id))
                {
                    await context.TenantMemberships.AddAsync(membership);
                }
            }

            await context.SaveChangesAsync();
            defaultUser = await context.Users.FirstAsync(user => user.Username == "admin");
            defaultMembership = await context.TenantMemberships.FirstAsync(tm => tm.UserId == defaultUser.Id);
            defaultTenant = await context.Tenants.FirstAsync(tenant => tenant.Id ==  defaultMembership.TenantId);
            Client.DefaultRequestHeaders.Add("X-Tenant-Slug", defaultTenant.Slug);
        }

        [Fact]
        public async Task Session_WithValidCredentials_ReturnsAccessTokenAndSecureRefreshCookie()
        {
            using var response = await LoginAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: CancellationToken.None);
            document.Should().NotBeNull();

            var body = document!.RootElement;
            body.GetProperty("accessToken").GetString().Should().NotBeNullOrWhiteSpace();
            body.GetProperty("tokenType").GetString().Should().Be("Bearer");
            body.GetProperty("expiresIn").GetInt32().Should().BePositive();
            body.GetProperty("username").GetString().Should().Be(defaultUser.Username);
            body.TryGetProperty("rawRefreshToken", out _).Should().BeFalse();

            var cookie = GetSetCookie(response).ToLowerInvariant();
            cookie.Should().Contain("httponly");
            cookie.Should().Contain("secure");
            cookie.Should().Contain("samesite=strict");
            GetRefreshToken(response).Should().NotBeNullOrWhiteSpace();
        }

        [Fact]
        public async Task Session_WithMissingCredentials_ReturnsUnprocessableEntity()
        {
            using var response = await Client.PostAsJsonAsync(
                "/api/v1/auth/session",
                new { Username = "", Password = "" },
                CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        }

        [Fact]
        public async Task Session_WithInvalidPassword_ReturnsUnauthorized()
        {
            using var response = await Client.PostAsJsonAsync(
                "/api/v1/auth/session",
                new { Username = defaultUser.Username, Password = "incorrect-password" },
                CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task RefreshToken_WithoutCookie_ReturnsUnauthorized()
        {
            using var response = await Client.PostAsync("/api/v1/auth/refresh-token", content: null, CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task RefreshToken_WithValidCookie_RotatesRefreshToken()
        {
            using var loginResponse = await LoginAsync();
            var originalRefreshToken = GetRefreshToken(loginResponse);

            using var refreshResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", originalRefreshToken);

            refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            using var document = await refreshResponse.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: CancellationToken.None);
            document.Should().NotBeNull();
            document!.RootElement.GetProperty("accessToken").GetString().Should().NotBeNullOrWhiteSpace();
            document.RootElement.TryGetProperty("rawRefreshToken", out _).Should().BeFalse();

            var rotatedRefreshToken = GetRefreshToken(refreshResponse);
            rotatedRefreshToken.Should().NotBe(originalRefreshToken);

            using var replayResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", originalRefreshToken);
            replayResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task Revoke_WithRefreshCookie_ClearsCookieAndRevokesToken()
        {
            using var loginResponse = await LoginAsync();
            var refreshToken = GetRefreshToken(loginResponse);

            using var revokeResponse = await PostWithRefreshCookieAsync("/api/v1/auth/revoke", refreshToken);

            revokeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
            var deletionCookie = GetSetCookie(revokeResponse).ToLowerInvariant();
            deletionCookie.Should().Contain("refreshtoken=");
            deletionCookie.Should().Contain("expires=");

            using var refreshResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", refreshToken);
            refreshResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // Feature 0007, S20. The second refresh is the one that proves that the revocation was saved.
        [Fact]
        public async Task Should_RejectTheActiveToken_When_ARotatedTokenOfItsSessionIsReused()
        {
            using var loginResponse = await LoginAsync();
            var firstToken = GetRefreshToken(loginResponse);
            using var refreshResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", firstToken);
            refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var activeToken = GetRefreshToken(refreshResponse);

            using var reuseResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", firstToken);
            using var activeResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", activeToken);

            reuseResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            activeResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // Feature 0007, S20: only the session of the reused token is closed.
        [Fact]
        public async Task Should_KeepTheOtherSessionOfTheUser_When_ARotatedTokenIsReused()
        {
            using var otherLoginResponse = await LoginAsync();
            using var loginResponse = await LoginAsync();
            var firstToken = GetRefreshToken(loginResponse);
            using var refreshResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", firstToken);
            using var reuseResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", firstToken);
            reuseResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

            using var otherResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", GetRefreshToken(otherLoginResponse));

            otherResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Feature 0007, S26.
        [Fact]
        public async Task Should_RejectTheActiveToken_When_TheUserLogsOutWithARotatedToken()
        {
            using var loginResponse = await LoginAsync();
            var firstToken = GetRefreshToken(loginResponse);
            using var refreshResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", firstToken);
            refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            using var revokeResponse = await PostWithRefreshCookieAsync("/api/v1/auth/revoke", firstToken);
            using var activeResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", GetRefreshToken(refreshResponse));

            revokeResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
            activeResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // Feature 0007, S21.
        [Fact]
        public async Task Should_ReturnTenantMismatchAndKeepTheToken_When_RefreshingWithTheSlugOfAnotherTenantOfTheUser()
        {
            var (username, slugA, slugB) = await AddUserWithTwoTenantsAsync();
            using var loginResponse = await LoginAsync(username, TwoTenantsPassword, slugA);
            var refreshToken = GetRefreshToken(loginResponse);

            using var mismatchResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", refreshToken, slugB);

            mismatchResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await GetErrorCodeAsync(mismatchResponse)).Should().Be(TenantErrorCodes.Mismatch);
            mismatchResponse.Headers.Contains("Set-Cookie").Should().BeFalse();

            // The token was not rotated, so it still works in its own tenant.
            using var refreshResponse = await PostWithRefreshCookieAsync("/api/v1/auth/refresh-token", refreshToken, slugA);
            refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            (await GetTenantRoleAsync(refreshResponse)).Should().Be(nameof(TenantRole.Member));
        }

        // Feature 0007, S22 (deferred from feature 0006, S11).
        [Fact]
        public async Task Should_ReturnTheRoleOfEachTenant_When_AUserOfTwoTenantsLogsInWithEachSlug()
        {
            var (username, slugA, slugB) = await AddUserWithTwoTenantsAsync();

            using var responseA = await LoginAsync(username, TwoTenantsPassword, slugA);
            using var responseB = await LoginAsync(username, TwoTenantsPassword, slugB);

            responseA.StatusCode.Should().Be(HttpStatusCode.OK);
            responseB.StatusCode.Should().Be(HttpStatusCode.OK);
            (await GetTenantRoleAsync(responseA)).Should().Be(nameof(TenantRole.Member));
            (await GetTenantRoleAsync(responseB)).Should().Be(nameof(TenantRole.Admin));
        }

        // Feature 0007, S23. TestAuthHandler signs in the legacy user, whatever the token.
        [Fact]
        public async Task Should_ReturnAccessDenied_When_ASignedInUserIsDeactivated()
        {
            using var activeResponse = await GetWarehousesAsLegacyUserAsync();
            activeResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            await SetLegacyUserActiveAsync(false);
            try
            {
                using var inactiveResponse = await GetWarehousesAsLegacyUserAsync();

                inactiveResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
                (await GetErrorCodeAsync(inactiveResponse)).Should().Be(TenantErrorCodes.AccessDenied);
            }
            finally
            {
                // The Auth tables are not cleaned between tests, and the other tests need this user.
                await SetLegacyUserActiveAsync(true);
            }
        }

        // Feature 0007, S24.
        [Fact]
        public async Task Should_StoreOnlyTheHashOfTheRefreshToken_When_AUserLogsIn()
        {
            using var loginResponse = await LoginAsync();
            // The cookie value is URL-encoded, and the token is Base64.
            var rawToken = Uri.UnescapeDataString(GetRefreshToken(loginResponse));

            await using var context = CreateAuthDbContext();
            var hash = Hash.ComputeSha256Hash(rawToken);
            var storedToken = await context.RefreshTokens.SingleAsync(token => token.TokenHash == hash, TestContext.Current.CancellationToken);
            storedToken.UserId.Should().Be(defaultUser.Id);
            storedToken.TenantId.Should().Be(defaultTenant.Id);
            storedToken.TokenHash.Should().NotBe(rawToken);
            (await context.RefreshTokens.AnyAsync(token => token.TokenHash == rawToken, TestContext.Current.CancellationToken)).Should().BeFalse();
        }

        // A new Member of tenant A and Admin of tenant B. The names are unique because the Auth tables are not cleaned between tests.
        private async Task<(string Username, string SlugA, string SlugB)> AddUserWithTwoTenantsAsync()
        {
            var suffix = Guid.NewGuid().ToString("N");
            var user = User.CreateActive("Two Tenants", $"two.tenants.{suffix}", $"{suffix}@example.com",
                new PasswordHasher<User>().HashPassword(null!, TwoTenantsPassword));
            var tenantA = Tenant.Create("Tenant A", $"tenant-a-{suffix}");
            var tenantB = Tenant.Create("Tenant B", $"tenant-b-{suffix}");
            tenantA.UpdateStatus(TenantStatus.Active);
            tenantB.UpdateStatus(TenantStatus.Active);

            await using var context = CreateAuthDbContext();
            context.Users.Add(user);
            context.Tenants.AddRange(tenantA, tenantB);
            context.TenantMemberships.AddRange(
                TenantMembership.Create(tenantA.Id, user.Id, TenantRole.Member),
                TenantMembership.Create(tenantB.Id, user.Id, TenantRole.Admin));
            await context.SaveChangesAsync();

            return (user.Username, tenantA.Slug, tenantB.Slug);
        }

        private async Task SetLegacyUserActiveAsync(bool isActive)
        {
            await using var context = CreateAuthDbContext();
            var user = await context.Users.SingleAsync(user => user.Id == SystemTenants.LegacyUserId, CancellationToken.None);
            user.IsActive = isActive;
            await context.SaveChangesAsync(CancellationToken.None);
        }

        private async Task<HttpResponseMessage> GetWarehousesAsLegacyUserAsync()
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/warehouses?pageNumber=1&pageSize=10");
            request.Headers.Add("X-Tenant-Slug", "legacy-tenant");
            return await Client.SendAsync(request, CancellationToken.None);
        }

        private Task<HttpResponseMessage> LoginAsync() => LoginAsync(defaultUser.Username, "Admin@123!", defaultTenant.Slug);

        private async Task<HttpResponseMessage> LoginAsync(string username, string password, string slug)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/session")
            {
                Content = JsonContent.Create(new { Username = username, Password = password })
            };
            request.Headers.Add("X-Tenant-Slug", slug);
            return await Client.SendAsync(request, CancellationToken.None);
        }

        // Without a slug, the request uses the one of the default tenant.
        private async Task<HttpResponseMessage> PostWithRefreshCookieAsync(string path, string refreshToken, string? slug = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path);
            request.Headers.Add("Cookie", $"refreshToken={refreshToken}");
            if (slug is not null)
            {
                request.Headers.Add("X-Tenant-Slug", slug);
            }
            return await Client.SendAsync(request, CancellationToken.None);
        }

        private static async Task<string?> GetErrorCodeAsync(HttpResponseMessage response)
        {
            using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: CancellationToken.None);
            return document!.RootElement.GetProperty("errorCode").GetString();
        }

        private static async Task<string> GetTenantRoleAsync(HttpResponseMessage response)
        {
            using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: CancellationToken.None);
            var accessToken = document!.RootElement.GetProperty("accessToken").GetString();
            return new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Claims
                .Single(claim => claim.Type == TenantConstants.TenantRoleClaimType).Value;
        }

        private static string GetRefreshToken(HttpResponseMessage response)
        {
            var cookie = GetSetCookie(response).Split(';', 2)[0];
            return cookie["refreshToken=".Length..];
        }

        private static string GetSetCookie(HttpResponseMessage response) => response.Headers
            .GetValues("Set-Cookie")
            .Single(cookie => cookie.StartsWith("refreshToken=", StringComparison.OrdinalIgnoreCase));
    }
}
