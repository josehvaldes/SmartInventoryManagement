
using Azure;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using SmartInventory.Provisioning.Application.Common.Jobs;
using SmartInventory.Provisioning.Contracts.Requests;
using SmartInventory.Provisioning.Contracts.Responses;
using SmartInventory.Provisioning.IntegrationTests.Infrastructure;
using System.Net.Http.Json;
using Xunit;

namespace SmartInventory.Provisioning.IntegrationTests.TenantRequets
{
    [Collection("Integration")]
    public class CreateTenantRequestTests(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {
        protected override async Task SeedDataAsync(SqlConnection connection)
        {
            await Task.CompletedTask;
        }

        [Fact]
        public async Task CreateTenantRequest_ReturnsCreatedResponseWithGeneratedValuesAndLinks()
        {
            var request = CreateValidRequest();

            var response = await Client.PostAsJsonAsync("/api/v1/public/tenantrequest", request, CancellationToken.None);

            response.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);
            response.Headers.Location.Should().NotBeNull();
            var responseData = await response.Content.ReadFromJsonAsync<TenantRequestResponse>(cancellationToken: CancellationToken.None);
            responseData.Should().NotBeNull();
            responseData!.Id.Should().NotBeEmpty();
            response.Headers.Location!.ToString().Should().Be($"/tenantrequest/{responseData.Id}");
            responseData.InvitationCode.Should().NotBeNullOrEmpty();
            responseData.Status.Should().Be("Requested");

            responseData.Links.Should().ContainSingle();
            var createLink = responseData.Links.Single();
            createLink.Rel.Should().Be("create-tenant-request");
            createLink.Method.Should().Be("POST");
            createLink.Href.Should().Be("/api/v1/public/tenantrequest");
        }

        [Fact]
        public async Task CreateTenantRequest_PersistsSubmittedData()
        {
            var request = CreateValidRequest();

            var response = await Client.PostAsJsonAsync("/api/v1/public/tenantrequest", request, CancellationToken.None);
            response.EnsureSuccessStatusCode();
            var responseData = await response.Content.ReadFromJsonAsync<TenantRequestResponse>(cancellationToken: CancellationToken.None);
            responseData.Should().NotBeNull();

            await using var db = CreateAuthDbContext();
            var persistedRequest = await db.TenantRequests.FindAsync([responseData!.Id], CancellationToken.None);
            persistedRequest.Should().NotBeNull();
            persistedRequest!.OwnerName.Should().Be(request.OwnerName);
            persistedRequest.OwnerEmail.Should().Be(request.OwnerEmail);
            persistedRequest.TenantName.Should().Be(request.TenantName);
            persistedRequest.Slug.Should().Be(request.Slug);
            persistedRequest.PhoneNumber.Should().Be(request.PhoneNumber);
            persistedRequest.InvitationCode.Should().Be(responseData.InvitationCode);
            persistedRequest.Status.ToString().Should().Be(responseData.Status);
        }

        [Fact]
        public async Task CreateTenantRequest_GeneratesDistinctIdentifiersForSeparateRequests()
        {
            var firstResponse = await Client.PostAsJsonAsync(
                "/api/v1/public/tenantrequest",
                CreateValidRequest("first-tenant"),
                CancellationToken.None);
            var secondResponse = await Client.PostAsJsonAsync(
                "/api/v1/public/tenantrequest",
                CreateValidRequest("second-tenant"),
                CancellationToken.None);

            firstResponse.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);
            secondResponse.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);
            var first = await firstResponse.Content.ReadFromJsonAsync<TenantRequestResponse>(cancellationToken: CancellationToken.None);
            var second = await secondResponse.Content.ReadFromJsonAsync<TenantRequestResponse>(cancellationToken: CancellationToken.None);
            first.Should().NotBeNull();
            second.Should().NotBeNull();
            first!.Id.Should().NotBe(second!.Id);
            first.InvitationCode.Should().NotBe(second.InvitationCode);
        }

        [Fact]
        public async Task CreateTenantRequest_WithInvalidData_ReturnsUnprocessableEntity()
        {
            var invalidRequest = new CreateTenantRequest
            {
                OwnerName = "", // Invalid: empty owner name
                OwnerEmail = "invalid-email", // Invalid: not a valid email format
                TenantName = "", // Invalid: empty tenant name
                Slug = "", // Invalid: empty slug
                PhoneNumber = "123" // Invalid: not a valid phone number format
            };
            var response = await Client.PostAsJsonAsync("/api/v1/public/tenantrequest", invalidRequest, CancellationToken.None);
            response.StatusCode.Should().Be(System.Net.HttpStatusCode.UnprocessableEntity);
            var errorResponse = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(cancellationToken: CancellationToken.None);
            errorResponse.Should().NotBeNull();
            
        }

        [Fact]
        public async Task CreateTenantRequest_WithDuplicateSlug_ReturnsConflict()
        {
            var request = CreateValidRequest("duplicate-slug");
            var firstResponse = await Client.PostAsJsonAsync("/api/v1/public/tenantrequest", request, CancellationToken.None);
            firstResponse.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);
            var secondResponse = await Client.PostAsJsonAsync("/api/v1/public/tenantrequest", request, CancellationToken.None);
            secondResponse.StatusCode.Should().Be(System.Net.HttpStatusCode.UnprocessableEntity);
            var errorResponse = await secondResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>(cancellationToken: CancellationToken.None);
            errorResponse.Should().NotBeNull();
            errorResponse!.Errors.Should().ContainKey("Slug");
        }

        [Fact]
        public async Task CreateTenantRequest_HangfireJobIsScheduled()
        {
            var request = CreateValidRequest("hangfire-test-tenant");
            var response = await Client.PostAsJsonAsync("/api/v1/public/tenantrequest", request, CancellationToken.None);
            response.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);
            var responseData = await response.Content.ReadFromJsonAsync<TenantRequestResponse>(cancellationToken: CancellationToken.None);
            responseData.Should().NotBeNull();
            var tenantRequestId = responseData!.Id;
            tenantRequestId.Should().NotBeEmpty();

            // Check if the Hangfire job is scheduled
            var monitoringApi = Fixture.HangfireMonitoring;
            var jobs = Fixture.HangfireMonitoring.EnqueuedJobs(JobQueues.Provisioning, 0, 100);

            var matchingJobs = jobs.Where(entry => entry.Value.Job is { } job
                                && job.Type == typeof(IProvisionTenantRequestJob)
                                && job.Method.Name == nameof(IProvisionTenantRequestJob.ExecuteAsync)
                                && job.Args.Count == 1
                                && Equals(job.Args[0], tenantRequestId));
            
            matchingJobs.Should().ContainSingle();
        }

        private static CreateTenantRequest CreateValidRequest(string slug = "test-tenant") => new()
        {
            OwnerName = "Test Owner",
            OwnerEmail = "test@test.com",
            TenantName = "Test Tenant",
            Slug = slug,
            PhoneNumber = "+1234567890"
        };
    }
}
