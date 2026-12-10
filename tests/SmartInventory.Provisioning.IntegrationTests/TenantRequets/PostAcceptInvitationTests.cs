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
using Xunit;

namespace SmartInventory.Provisioning.IntegrationTests.TenantRequets
{
    [Collection("Integration")]
    public class PostAcceptInvitationTests(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {
        private const string Endpoint = "/api/v1/public/acceptinvitation";
        private List<TenantRequest> _tenantRequests = null!;
        private List<TenantInvitation> _tenantInvitations = null!;

        protected override async Task SeedDataAsync(SqlConnection connection)
        {
            await using var context = CreateAuthDbContext();
            _tenantRequests = TenantRequestsData.GetTenantRequests();
            context.TenantRequests.AddRange(_tenantRequests);
            _tenantInvitations = TenantInvitationsData.GetTenantInvitations();
            context.TenantInvitations.AddRange(_tenantInvitations);

            var invitation = InvitationFor(TenantRequestStatus.Invited);
            context.Entry(invitation).Property(item => item.ExpiresAt).CurrentValue = DateTime.UtcNow.AddDays(7);
            await context.SaveChangesAsync();
        }

        [Fact]
        public async Task Should_AcceptInvitationAndPersistProvisioning_When_CodeIsValidAndAnonymous()
        {
            var invitation = InvitationFor(TenantRequestStatus.Invited);
            var before = DateTime.UtcNow;

            var response = await PostCodeAsync(invitation.Id.ToString("N"));

            await AssertSuccessAsync(response, invitation.TenantRequestId, TenantRequestStatus.Provisioning);
            await using var context = CreateAuthDbContext();
            var savedRequest = await context.TenantRequests.SingleAsync(item => item.Id == invitation.TenantRequestId, TestContext.Current.CancellationToken);
            var savedInvitation = await context.TenantInvitations.SingleAsync(item => item.Id == invitation.Id, TestContext.Current.CancellationToken);
            savedRequest.Status.Should().Be(TenantRequestStatus.Provisioning);
            savedInvitation.AcceptedAt.Should().NotBeNull();
            savedInvitation.AcceptedAt!.Value.Should().BeOnOrAfter(before).And.BeOnOrBefore(DateTime.UtcNow);
            savedInvitation.RevokedAt.Should().BeNull();
        }

        [Fact]
        public async Task Should_ReturnSameResultWithoutChangingAcceptance_When_PostedTwice()
        {
            var invitation = InvitationFor(TenantRequestStatus.Invited);
            var code = invitation.Id.ToString("N");
            var first = await PostCodeAsync(code);
            await AssertSuccessAsync(first, invitation.TenantRequestId, TenantRequestStatus.Provisioning);

            DateTime? acceptedAt;
            await using (var context = CreateAuthDbContext())
            {
                acceptedAt = (await context.TenantInvitations.SingleAsync(item => item.Id == invitation.Id, TestContext.Current.CancellationToken)).AcceptedAt;
            }
            acceptedAt.Should().NotBeNull();

            var second = await PostCodeAsync(code);

            await AssertSuccessAsync(second, invitation.TenantRequestId, TenantRequestStatus.Provisioning);
            await using var verification = CreateAuthDbContext();
            (await verification.TenantRequests.SingleAsync(item => item.Id == invitation.TenantRequestId, TestContext.Current.CancellationToken)).Status
                .Should().Be(TenantRequestStatus.Provisioning);
            (await verification.TenantInvitations.SingleAsync(item => item.Id == invitation.Id, TestContext.Current.CancellationToken)).AcceptedAt
                .Should().Be(acceptedAt);
        }

        [Theory]
        [InlineData(TenantRequestStatus.Provisioning)]
        [InlineData(TenantRequestStatus.Completed)]
        public async Task Should_ReturnExistingStatusWithoutChangingAcceptance_When_InvitationWasAlreadyAccepted(TenantRequestStatus status)
        {
            var invitation = InvitationFor(status);
            var originalAcceptedAt = invitation.AcceptedAt;
            originalAcceptedAt.Should().NotBeNull();

            var response = await PostCodeAsync(invitation.Id.ToString("N"));

            await AssertSuccessAsync(response, invitation.TenantRequestId, status);
            await using var context = CreateAuthDbContext();
            (await context.TenantRequests.SingleAsync(item => item.Id == invitation.TenantRequestId, TestContext.Current.CancellationToken)).Status.Should().Be(status);
            (await context.TenantInvitations.SingleAsync(item => item.Id == invitation.Id, TestContext.Current.CancellationToken)).AcceptedAt.Should().Be(originalAcceptedAt);
        }

        [Fact]
        public async Task Should_TrimCode_When_CodeHasSurroundingWhitespace()
        {
            var invitation = InvitationFor(TenantRequestStatus.Invited);

            var response = await PostCodeAsync($"  {invitation.Id:N}  ");

            await AssertSuccessAsync(response, invitation.TenantRequestId, TenantRequestStatus.Provisioning);
            await using var context = CreateAuthDbContext();
            (await context.TenantInvitations.SingleAsync(item => item.Id == invitation.Id, TestContext.Current.CancellationToken)).AcceptedAt.Should().NotBeNull();
        }

        [Fact]
        public async Task Should_ExpireRequestAndKeepInvitationUnaccepted_When_InvitationHasExpired()
        {
            var invitation = InvitationFor(TenantRequestStatus.Invited);
            await using (var context = CreateAuthDbContext())
            {
                var saved = await context.TenantInvitations.SingleAsync(item => item.Id == invitation.Id, TestContext.Current.CancellationToken);
                context.Entry(saved).Property(item => item.ExpiresAt).CurrentValue = DateTime.UtcNow.AddDays(-1);
                await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            var first = await PostCodeAsync(invitation.Id.ToString("N"));
            await AssertProblemAsync(first, HttpStatusCode.Gone, "Invitation Expired", "The invitation has expired.");
            var second = await PostCodeAsync(invitation.Id.ToString("N"));
            await AssertProblemAsync(second, HttpStatusCode.Gone, "Invitation Expired", "The invitation has expired.");

            await using var verification = CreateAuthDbContext();
            (await verification.TenantRequests.SingleAsync(item => item.Id == invitation.TenantRequestId, TestContext.Current.CancellationToken)).Status
                .Should().Be(TenantRequestStatus.Expired);
            (await verification.TenantInvitations.SingleAsync(item => item.Id == invitation.Id, TestContext.Current.CancellationToken)).AcceptedAt.Should().BeNull();
        }

        [Fact]
        public async Task Should_ReturnConflictWithoutChangingRequest_When_InvitationIsRevoked()
        {
            var invitation = InvitationFor(TenantRequestStatus.Invited);
            var revokedAt = DateTime.UtcNow.AddMinutes(-1);
            await using (var context = CreateAuthDbContext())
            {
                var saved = await context.TenantInvitations.SingleAsync(item => item.Id == invitation.Id, TestContext.Current.CancellationToken);
                context.Entry(saved).Property(item => item.RevokedAt).CurrentValue = revokedAt;
                await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            var response = await PostCodeAsync(invitation.Id.ToString("N"));

            await AssertProblemAsync(response, HttpStatusCode.Conflict, "Invitation Revoked", "The invitation has been revoked.");
            await using var verification = CreateAuthDbContext();
            (await verification.TenantRequests.SingleAsync(item => item.Id == invitation.TenantRequestId, TestContext.Current.CancellationToken)).Status
                .Should().Be(TenantRequestStatus.Invited);
            var savedInvitation = await verification.TenantInvitations.SingleAsync(item => item.Id == invitation.Id, TestContext.Current.CancellationToken);
            savedInvitation.AcceptedAt.Should().BeNull();
            savedInvitation.RevokedAt.Should().Be(revokedAt);
        }

        [Fact]
        public async Task Should_ReturnNotFoundWithoutChangingInvitation_When_CodeIsUnknown()
        {
            var invitation = InvitationFor(TenantRequestStatus.Invited);
            var unknownCode = Guid.NewGuid().ToString("N");

            var response = await PostCodeAsync(unknownCode);

            await AssertProblemAsync(response, HttpStatusCode.NotFound, "Not Found", "The invitation was not found.");
            var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            body.Should().NotContain(unknownCode);
            await AssertInvitedAndUnacceptedAsync(invitation);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Should_ReturnValidationProblem_When_CodeIsMissingOrWhitespace(string? code)
        {
            var invitation = InvitationFor(TenantRequestStatus.Invited);

            var response = await PostCodeAsync(code);

            await AssertValidationProblemAsync(response);
            await AssertInvitedAndUnacceptedAsync(invitation);
        }

        [Fact]
        public async Task Should_ReturnValidationProblem_When_CodeExceedsMaximumLength()
        {
            var invitation = InvitationFor(TenantRequestStatus.Invited);

            var response = await PostCodeAsync(new string('a', 101));

            await AssertValidationProblemAsync(response);
            await AssertInvitedAndUnacceptedAsync(invitation);
        }

        private TenantInvitation InvitationFor(TenantRequestStatus status)
        {
            var requestId = _tenantRequests.Single(request => request.Status == status).Id;
            return _tenantInvitations.Single(invitation => invitation.TenantRequestId == requestId);
        }

        private Task<HttpResponseMessage> PostCodeAsync(string? code) =>
            Client.PostAsJsonAsync(Endpoint, new AcceptTenantInvitationRequest { Code = code! }, CancellationToken.None);

        private static async Task AssertSuccessAsync(HttpResponseMessage response, Guid requestId, TenantRequestStatus status)
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var result = await response.Content.ReadFromJsonAsync<AcceptTenantInvitationResponse>();
            result.Should().NotBeNull();
            result!.TenantRequestId.Should().Be(requestId);
            result.Status.Should().Be(status.ToString());
        }

        private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string title, string detail)
        {
            response.StatusCode.Should().Be(status);
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            problem.Should().NotBeNull();
            problem!.Status.Should().Be((int)status);
            problem.Title.Should().Be(title);
            problem.Detail.Should().Be(detail);
        }

        private static async Task AssertValidationProblemAsync(HttpResponseMessage response)
        {
            response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
            var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
            problem.Should().NotBeNull();
            problem!.Errors.Should().ContainKey("Code");
        }

        private async Task AssertInvitedAndUnacceptedAsync(TenantInvitation invitation)
        {
            await using var context = CreateAuthDbContext();
            (await context.TenantRequests.SingleAsync(item => item.Id == invitation.TenantRequestId)).Status
                .Should().Be(TenantRequestStatus.Invited);
            (await context.TenantInvitations.SingleAsync(item => item.Id == invitation.Id)).AcceptedAt.Should().BeNull();
        }
    }
}
