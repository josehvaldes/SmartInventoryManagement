using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Provisioning.Contracts.Requests;
using SmartInventory.Provisioning.Contracts.Responses;
using SmartInventory.Provisioning.IntegrationTests.Data;
using SmartInventory.Provisioning.IntegrationTests.Infrastructure;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace SmartInventory.Provisioning.IntegrationTests.TenantRequets
{
    [Collection("Integration")]
    public class PostTenantSetupTests(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {
        private const string Endpoint = "/api/v1/public/tenantsetup";
        private List<TenantRequest> _tenantRequests = null!;
        private List<TenantInvitation> _tenantInvitations = null!;

        protected override async Task SeedDataAsync(SqlConnection connection)
        {
            await using var context = CreateAuthDbContext();
            _tenantRequests = TenantRequestsData.GetTenantRequests();
            context.TenantRequests.AddRange(_tenantRequests);
            _tenantInvitations = TenantInvitationsData.GetTenantInvitations();
            context.TenantInvitations.AddRange(_tenantInvitations);

            var invitation = InvitationFor(TenantRequestStatus.Provisioning);
            context.Entry(invitation).Property(item => item.ExpiresAt).CurrentValue = DateTime.UtcNow.AddDays(7);
            context.Entry(invitation).Property(item => item.AcceptedAt).CurrentValue = DateTime.UtcNow.AddDays(6);
            await context.SaveChangesAsync();

        }

        private TenantInvitation InvitationFor(TenantRequestStatus status)
        {
            var requestId = _tenantRequests.Single(request => request.Status == status).Id;
            return _tenantInvitations.Single(invitation => invitation.TenantRequestId == requestId);
        }

        [Fact]
        public async Task Should_CompleteProvisioningSetup_When_CodeIsValid()
        {
            var invitation = InvitationFor(TenantRequestStatus.Provisioning);
            var tenantRequest = _tenantRequests.Single(request => request.Id == invitation.TenantRequestId);
            var request = new TenantSetupRequest
            {
                Code = invitation.Id.ToString("N"), //id is the invitation code
                OwnerName = "New Owner",
                TenantUsername = "newowner",
                Password = "Password123!",
                ConfirmPassword = "Password123!"
            };

            var response = await Client.PostAsJsonAsync(Endpoint, request, CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var responseData = await response.Content.ReadFromJsonAsync<TenantSetupResponse>(cancellationToken: CancellationToken.None);
            responseData.Should().NotBeNull();
            responseData!.TenantId.Should().NotBeEmpty();
            responseData.UserId.Should().NotBeEmpty();
            responseData.Role.Should().Be(TenantRole.Admin.ToString());
            responseData.TenantStatus.Should().Be(TenantStatus.Active.ToString());
            responseData.TenantName.Should().Be(tenantRequest.TenantName);
            responseData.TenantSlug.Should().Be(tenantRequest.Slug);
            responseData.TenantUsername.Should().Be(request.TenantUsername);
            responseData.TenantOwnerEmail.Should().Be(tenantRequest.OwnerEmail);

            await using var context = CreateAuthDbContext();
            var savedTenant = await context.Tenants.SingleAsync(item => item.Id == responseData.TenantId, TestContext.Current.CancellationToken);
            savedTenant.Name.Should().Be(tenantRequest.TenantName);
            savedTenant.Slug.Should().Be(tenantRequest.Slug);
            savedTenant.Status.Should().Be(TenantStatus.Active);

            var savedUser = await context.Users.SingleAsync(item => item.Id == responseData.UserId, TestContext.Current.CancellationToken);
            savedUser.Name.Should().Be(request.OwnerName);
            savedUser.Username.Should().Be(request.TenantUsername);
            savedUser.Email.Should().Be(tenantRequest.OwnerEmail);
            savedUser.IsActive.Should().BeTrue();
            savedUser.PasswordHash.Should().NotBe(request.Password);
            new PasswordHasher<User>().VerifyHashedPassword(savedUser, savedUser.PasswordHash, request.Password)
                .Should().Be(PasswordVerificationResult.Success);

            var savedMembership = await context.TenantMemberships.SingleAsync(
                item => item.TenantId == responseData.TenantId && item.UserId == responseData.UserId,
                TestContext.Current.CancellationToken);
            savedMembership.Role.Should().Be(TenantRole.Admin);
            savedMembership.IsActive.Should().BeTrue();

            var savedRequest = await context.TenantRequests.SingleAsync(
                item => item.Id == tenantRequest.Id,
                TestContext.Current.CancellationToken);
            savedRequest.Status.Should().Be(TenantRequestStatus.Completed);
            savedRequest.TenantId.Should().Be(responseData.TenantId);
            savedRequest.CompletedAt.Should().NotBeNull();
        }

        [Fact]
        public async Task Should_ReturnConflictWithoutChangingSetup_When_CodeWasAlreadyUsed()
        {
            var invitation = InvitationFor(TenantRequestStatus.Provisioning);
            var tenantRequest = _tenantRequests.Single(request => request.Id == invitation.TenantRequestId);
            var request = new TenantSetupRequest
            {
                Code = invitation.Id.ToString("N"),
                OwnerName = "New Owner",
                TenantUsername = "newowner",
                Password = "Password123!",
                ConfirmPassword = "Password123!"
            };

            var firstResponse = await Client.PostAsJsonAsync(Endpoint, request, CancellationToken.None);
            firstResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            var retryResponse = await Client.PostAsJsonAsync(Endpoint, request, CancellationToken.None);

            retryResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
            var problem = await retryResponse.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken: CancellationToken.None);
            problem.Should().NotBeNull();
            problem!.Status.Should().Be((int)HttpStatusCode.Conflict);
            problem.Title.Should().Be("Tenant Setup Conflict");

            await using var context = CreateAuthDbContext();
            var savedTenant = await context.Tenants.SingleAsync(item => item.Slug == tenantRequest.Slug, TestContext.Current.CancellationToken);
            (await context.Users.CountAsync(item => item.Username == request.TenantUsername, TestContext.Current.CancellationToken)).Should().Be(1);
            (await context.TenantMemberships.CountAsync(item => item.TenantId == savedTenant.Id, TestContext.Current.CancellationToken)).Should().Be(1);

            var savedRequest = await context.TenantRequests.SingleAsync(
                item => item.Id == tenantRequest.Id,
                TestContext.Current.CancellationToken);
            savedRequest.Status.Should().Be(TenantRequestStatus.Completed);
            savedRequest.TenantId.Should().Be(savedTenant.Id);
        }

    }
}
