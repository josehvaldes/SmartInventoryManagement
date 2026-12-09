using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Provisioning.Contracts.Requests;
using SmartInventory.Provisioning.Contracts.Responses;
using SmartInventory.Provisioning.IntegrationTests.Data;
using SmartInventory.Provisioning.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace SmartInventory.Provisioning.IntegrationTests.TenantRequets
{
    [Collection("Integration")]
    public class PatchTenantRequestsById(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {
        private const string TestUserId = "11111111-1111-1111-1111-111111111111";
        private List<TenantRequest> _tenantRequests = null!;

        protected override async Task SeedDataAsync(SqlConnection connection)
        {
            await using var context = CreateAuthDbContext();
            _tenantRequests = TenantRequestsData.GetTenantRequests();
            context.TenantRequests.AddRange(_tenantRequests);
            await context.SaveChangesAsync();
        }

        [Theory]
        [InlineData("  iNvItEd  ", "  Approved  ", "Invited", "Approved")]
        [InlineData("rejected", "  Duplicate request  ", "Rejected", "Duplicate request")]
        [InlineData("Invited", null, "Invited", null)]
        public async Task Should_RecordDecision_When_RequestedTenantIsUpdated(
            string status, string? reason, string expectedStatus, string? expectedReason)
        {
            AddDefaultAuthorizationHeader();
            var tenantRequest = _tenantRequests.First(x => x.Status == TenantRequestStatus.Requested);
            var requestBody = new UpdateTenantRequestStatusRequest { Status = status, Reason = reason };

            var response = await Client.PatchAsJsonAsync($"/api/v1/tenantrequests/{tenantRequest.Id}", requestBody, CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var json = await response.Content.ReadAsStringAsync(CancellationToken.None);
            var result = JsonSerializer.Deserialize<TenantRequestResponse>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            result.Should().NotBeNull();
            result!.Id.Should().Be(tenantRequest.Id);
            result.Status.Should().Be(expectedStatus);
            result.DecisionReason.Should().Be(expectedReason);
            result.DecidedBy.Should().Be("Test User");
            result.DecidedAt.Should().NotBeNull();
            using var document = JsonDocument.Parse(json);
            document.RootElement.TryGetProperty("invitationCode", out _).Should().BeFalse();

            await using var context = CreateAuthDbContext();
            var saved = await context.TenantRequests.SingleAsync(x => x.Id == tenantRequest.Id, CancellationToken.None);
            saved.Status.ToString().Should().Be(expectedStatus);
            saved.DecidedById.Should().Be(TestUserId);
            saved.DecidedBy.Should().Be("Test User");
            saved.DecidedAt.Should().NotBeNull();
            saved.DecisionReason.Should().Be(expectedReason);
            if (expectedStatus == "Invited")
            {
                saved.InvitationCode.Should().NotBeNullOrEmpty();
            }
            else
            {
                saved.InvitationCode.Should().BeEmpty();
            }
        }

        [Theory]
        [InlineData("", "reason", "Status")]
        [InlineData("unknown", "reason", "Status")]
        [InlineData("Provisioning", "reason", "Status")]
        [InlineData("Rejected", null, "Reason")]
        [InlineData("Rejected", "   ", "Reason")]
        public async Task Should_ReturnValidationProblem_When_RequestIsInvalid(string status, string? reason, string expectedField)
        {
            AddDefaultAuthorizationHeader();
            var tenantRequest = _tenantRequests.First(x => x.Status == TenantRequestStatus.Requested);
            var requestBody = new UpdateTenantRequestStatusRequest { Status = status, Reason = reason };

            var response = await Client.PatchAsJsonAsync($"/api/v1/tenantrequests/{tenantRequest.Id}", requestBody, CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
            var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(CancellationToken.None);
            problem.Should().NotBeNull();
            problem!.Errors.Should().ContainKey(expectedField);
            await AssertUnchangedAsync(tenantRequest);
        }

        [Fact]
        public async Task Should_ReturnValidationProblem_When_ReasonExceedsMaximumLength()
        {
            AddDefaultAuthorizationHeader();
            var tenantRequest = _tenantRequests.First(x => x.Status == TenantRequestStatus.Requested);
            var requestBody = new UpdateTenantRequestStatusRequest { Status = "Rejected", Reason = new string('a', 501) };

            var response = await Client.PatchAsJsonAsync($"/api/v1/tenantrequests/{tenantRequest.Id}", requestBody, CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
            var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(CancellationToken.None);
            problem.Should().NotBeNull();
            problem!.Errors.Should().ContainKey("Reason");
            await AssertUnchangedAsync(tenantRequest);
        }

        [Theory]
        [InlineData(TenantRequestStatus.Invited, "Invited")]
        [InlineData(TenantRequestStatus.Invited, "Rejected")]
        [InlineData(TenantRequestStatus.Rejected, "Invited")]
        [InlineData(TenantRequestStatus.Completed, "Rejected")]
        public async Task Should_ReturnConflict_When_TransitionIsNotAllowed(TenantRequestStatus currentStatus, string newStatus)
        {
            AddDefaultAuthorizationHeader();
            var tenantRequest = _tenantRequests.First(x => x.Status == currentStatus);
            var requestBody = new UpdateTenantRequestStatusRequest { Status = newStatus, Reason = "Decision" };

            var response = await Client.PatchAsJsonAsync($"/api/v1/tenantrequests/{tenantRequest.Id}", requestBody, CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(CancellationToken.None);
            problem.Should().NotBeNull();
            problem!.Title.Should().Be("Invalid Status Transition");
            await AssertUnchangedAsync(tenantRequest);
        }

        [Fact]
        public async Task Should_ReturnNotFound_When_TenantRequestDoesNotExist()
        {
            AddDefaultAuthorizationHeader();
            var id = Guid.NewGuid();
            var requestBody = new UpdateTenantRequestStatusRequest { Status = "Invited" };

            var response = await Client.PatchAsJsonAsync($"/api/v1/tenantrequests/{id}", requestBody, CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(CancellationToken.None);
            problem.Should().NotBeNull();
            problem!.Detail.Should().Contain(id.ToString());
        }

        [Fact]
        public async Task Should_ReturnUnauthorized_When_AuthorizationIsMissing()
        {
            var tenantRequest = _tenantRequests.First(x => x.Status == TenantRequestStatus.Requested);
            var requestBody = new UpdateTenantRequestStatusRequest { Status = "Invited" };

            var response = await Client.PatchAsJsonAsync($"/api/v1/tenantrequests/{tenantRequest.Id}", requestBody, CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            await AssertUnchangedAsync(tenantRequest);
        }

        private async Task AssertUnchangedAsync(TenantRequest original)
        {
            await using var context = CreateAuthDbContext();
            var saved = await context.TenantRequests.SingleAsync(x => x.Id == original.Id);
            saved.Status.Should().Be(original.Status);
            saved.DecidedById.Should().Be(original.DecidedById);
            saved.DecidedBy.Should().Be(original.DecidedBy);
            saved.DecidedAt.Should().Be(original.DecidedAt);
            saved.DecisionReason.Should().Be(original.DecisionReason);
            saved.InvitationCode.Should().Be(original.InvitationCode);
        }
    }
}
