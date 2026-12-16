using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Provisioning.Contracts.Requests;
using SmartInventory.Provisioning.IntegrationTests.Data;
using SmartInventory.Provisioning.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace SmartInventory.Provisioning.IntegrationTests.Authorization
{
    /// <summary>
    /// Feature 0003, scenarios S9 to S14: checks which policy protects each endpoint.
    /// The unit tests check the roles of each policy, so they cannot notice an endpoint with the wrong one.
    /// </summary>
    [Collection("Integration")]
    public class EndpointAuthorizationTests(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {
        private const string TenantRequestsUrl = "/api/v1/tenantrequests";
        private TenantRequest _requestedTenant = null!;

        protected override async Task SeedDataAsync(SqlConnection connection)
        {
            await using var context = CreateAuthDbContext();
            var tenantRequests = TenantRequestsData.GetTenantRequests();
            context.TenantRequests.AddRange(tenantRequests);
            await context.SaveChangesAsync();
            _requestedTenant = tenantRequests.First(x => x.Status == TenantRequestStatus.Requested);
        }

        // S9. PATCH /tenantrequests/{id} without a token is covered in PatchTenantRequestsById.
        [Theory]
        [InlineData("/api/v1/whoami")]
        [InlineData(TenantRequestsUrl)]
        [InlineData("/health")]
        [InlineData("/healthz")]
        [InlineData("/hangfire")]
        [InlineData("/openapi/v1.json")]
        public async Task Should_ReturnUnauthorized_When_ProtectedEndpointIsCalledWithoutToken(string url)
        {
            var response = await Client.GetAsync(url, CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // S10
        [Theory]
        [InlineData("/api/v1/whoami")]
        [InlineData(TenantRequestsUrl)]
        public async Task Should_ReturnForbidden_When_UserHasNoRole(string url)
        {
            AddAuthorizationHeaderWithRoles();

            var response = await Client.GetAsync(url, CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // S11
        [Fact]
        public async Task Should_ListButNotUpdateTenantRequests_When_UserIsPlatformOperator()
        {
            AddAuthorizationHeaderWithRoles("PlatformOperator");

            var getResponse = await Client.GetAsync(TenantRequestsUrl, CancellationToken.None);
            var patchResponse = await AcceptRequestedTenantAsync();

            getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            patchResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            var saved = await GetSavedTenantRequestAsync();
            saved.Status.Should().Be(TenantRequestStatus.Requested);
            saved.DecidedById.Should().BeNull();
            saved.DecidedAt.Should().BeNull();
        }

        // S12
        [Fact]
        public async Task Should_UpdateTenantRequest_When_UserIsInvitationApprover()
        {
            AddAuthorizationHeaderWithRoles("InvitationApprover");

            var response = await AcceptRequestedTenantAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await GetSavedTenantRequestAsync()).Status.Should().Be(TenantRequestStatus.Invited);
        }

        // S13
        [Theory]
        [InlineData("InvitationApprover", HttpStatusCode.Forbidden)]
        [InlineData("PlatformOperator", HttpStatusCode.OK)]
        public async Task Should_AllowHangfireDashboardByRole_When_UserIsAuthenticated(string role, HttpStatusCode expected)
        {
            AddAuthorizationHeaderWithRoles(role);

            var response = await Client.GetAsync("/hangfire", CancellationToken.None);

            response.StatusCode.Should().Be(expected);
        }

        // S14
        [Fact]
        public async Task Should_ReturnMetrics_When_TokenIsMissing()
        {
            var response = await Client.GetAsync("/metrics", CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        private Task<HttpResponseMessage> AcceptRequestedTenantAsync() =>
            Client.PatchAsJsonAsync(
                $"{TenantRequestsUrl}/{_requestedTenant.Id}",
                new UpdateTenantRequestStatusRequest { Status = "Invited" },
                CancellationToken.None);

        private async Task<TenantRequest> GetSavedTenantRequestAsync()
        {
            await using var context = CreateAuthDbContext();
            return await context.TenantRequests.SingleAsync(x => x.Id == _requestedTenant.Id, CancellationToken.None);
        }
    }
}
