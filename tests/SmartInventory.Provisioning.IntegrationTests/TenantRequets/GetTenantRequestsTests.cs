using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using SmartInventory.Provisioning.Contracts;
using SmartInventory.Provisioning.Contracts.Responses;
using SmartInventory.Provisioning.IntegrationTests.Data;
using SmartInventory.Provisioning.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace SmartInventory.Provisioning.IntegrationTests.TenantRequets
{
    [Collection("Integration")]
    public class GetTenantRequestsTests(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {
        protected override async Task SeedDataAsync(SqlConnection connection)
        {
            await using var context = CreateAuthDbContext();
            var tenantRequests = TenantRequestsData.GetTenantRequests();
            context.TenantRequests.AddRange(tenantRequests);
            await context.SaveChangesAsync();

        }
        [Fact]
        public async Task GetTenantRequests_ReturnsOkResponse()
        {
            AddDefaultAuthorizationHeader();
            var query = "status=requested&pageNumber=1&pageSize=10";
            var response = await Client.GetAsync($"/api/v1/tenantrequests?{query}", CancellationToken.None);
            response.StatusCode.Should().Be(HttpStatusCode.OK);

            var page = await response.Content.ReadFromJsonAsync<PagedResponse<TenantRequestResponse>>(CancellationToken.None);
            page.Should().NotBeNull();
            page!.Items.Should().NotBeNull();
            page.Items.Should().NotBeEmpty();
            page.Items.Count.Should().Be(3);
        }

        [Fact]
        public async Task GetTenantRequests_WithoutStatusFiltersDefaultsToRequested()
        {
            AddDefaultAuthorizationHeader();

            var response = await Client.GetAsync("/api/v1/tenantrequests?pageNumber=1&pageSize=10", CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var page = await response.Content.ReadFromJsonAsync<PagedResponse<TenantRequestResponse>>(CancellationToken.None);
            page.Should().NotBeNull();
            page!.Items.Should().HaveCount(3);
            page.Items.Should().OnlyContain(item => item.Status == "Requested");
            page.TotalCount.Should().Be(3);
            page.PageNumber.Should().Be(1);
            page.PageSize.Should().Be(10);
            page.TotalPages.Should().Be(1);
            page.HasPreviousPage.Should().BeFalse();
            page.HasNextPage.Should().BeFalse();
        }

        [Theory]
        [InlineData("Invited", 1)]
        [InlineData("Provisioning", 1)]
        [InlineData("Completed", 1)]
        [InlineData("Rejected", 1)]
        [InlineData("Expired", 1)]
        public async Task GetTenantRequests_WithStatus_ReturnsOnlyMatchingRequests(string status, int expectedCount)
        {
            AddDefaultAuthorizationHeader();

            var response = await Client.GetAsync($"/api/v1/tenantrequests?status={status}", CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var page = await response.Content.ReadFromJsonAsync<PagedResponse<TenantRequestResponse>>(CancellationToken.None);
            page.Should().NotBeNull();
            page!.Items.Should().HaveCount(expectedCount);
            page.TotalCount.Should().Be(expectedCount);
            page.Items.Should().OnlyContain(item => item.Status.Equals(status, StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task GetTenantRequests_WithSecondPage_ReturnsRemainingRequestedRequests()
        {
            AddDefaultAuthorizationHeader();

            var response = await Client.GetAsync("/api/v1/tenantrequests?pageNumber=2&pageSize=2", CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var page = await response.Content.ReadFromJsonAsync<PagedResponse<TenantRequestResponse>>(CancellationToken.None);
            page.Should().NotBeNull();
            page!.Items.Should().ContainSingle();
            page.TotalCount.Should().Be(3);
            page.PageNumber.Should().Be(2);
            page.PageSize.Should().Be(2);
            page.TotalPages.Should().Be(2);
            page.HasPreviousPage.Should().BeTrue();
            page.HasNextPage.Should().BeFalse();
        }

        [Fact]
        public async Task GetTenantRequests_WithUnknownStatus_ReturnsUnprocessableEntity()
        {
            AddDefaultAuthorizationHeader();

            var response = await Client.GetAsync("/api/v1/tenantrequests?status=unknown", CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
            var errorResponse = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(CancellationToken.None);
            errorResponse.Should().NotBeNull();
            errorResponse!.Errors.Should().ContainKey("Status");
        }

        [Theory]
        [InlineData(0, 10)]
        [InlineData(1, 0)]
        [InlineData(1, 101)]
        public async Task GetTenantRequests_WithInvalidPagination_ReturnsUnprocessableEntity(int pageNumber, int pageSize)
        {
            AddDefaultAuthorizationHeader();

            var response = await Client.GetAsync(
                $"/api/v1/tenantrequests?pageNumber={pageNumber}&pageSize={pageSize}",
                CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        }

        [Fact]
        public async Task GetTenantRequests_WithoutAuthorization_ReturnsUnauthorized()
        {
            var response = await Client.GetAsync("/api/v1/tenantrequests", CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }
}
