using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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
    public class PostTenantSetupExistingOwner(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {

        private const string Endpoint = "/api/v1/public/tenantsetup/existing-owner";
        private List<TenantRequest> _tenantRequests = null!;
        private List<TenantInvitation> _tenantInvitations = null!;
        private string existingOwnerEmail = "happy.bakery@example.com";
        private string existingOwnerPwd = "Admin@123!";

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

            _tenantRequests = TenantRequestsData.GetTenantRequests();
            context.TenantRequests.AddRange(_tenantRequests);
            _tenantInvitations = TenantInvitationsData.GetTenantInvitations();
            context.TenantInvitations.AddRange(_tenantInvitations);

            var invitation = InvitationFor(TenantRequestStatus.Provisioning, existingOwnerEmail);
            context.Entry(invitation).Property(item => item.ExpiresAt).CurrentValue = DateTime.UtcNow.AddDays(7);
            context.Entry(invitation).Property(item => item.AcceptedAt).CurrentValue = DateTime.UtcNow.AddDays(6);


            await context.SaveChangesAsync();
        }

        private TenantInvitation InvitationFor(TenantRequestStatus status, string ownerEmail)
        {
            var requestId = _tenantRequests.Single(request => request.Status == status && request.OwnerEmail == ownerEmail).Id;
            return _tenantInvitations.Single(invitation => invitation.TenantRequestId == requestId);
        }

        [Fact]
        public async Task Should_CompleteProvisioningSetup_When_CodeIsValid() 
        {
            var status = TenantRequestStatus.Provisioning;

            var tenantRequest = _tenantRequests.Single(request => request.Status == status && request.OwnerEmail == existingOwnerEmail);
            var invitation = _tenantInvitations.Single(invitation => invitation.TenantRequestId == tenantRequest.Id);
            User owner;
            TenantMembership existingMembership;
            int userCount;
            await using (var seedContext = CreateAuthDbContext())
            {
                owner = await seedContext.Users.AsNoTracking().SingleAsync(user => user.Email == existingOwnerEmail, TestContext.Current.CancellationToken);
                userCount = await seedContext.Users.CountAsync(TestContext.Current.CancellationToken);
                var existingTenant = Tenant.Create("Existing tenant", "existing-tenant");
                existingMembership = TenantMembership.Create(existingTenant.Id, owner.Id, TenantRole.Member);
                seedContext.Tenants.Add(existingTenant);
                seedContext.TenantMemberships.Add(existingMembership);
                await seedContext.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            var request = new ExistingOwnerTenantSetupRequest
            {
                Code = invitation.Id.ToString("N"), //id is the invitation code
                Password = existingOwnerPwd,
            };

            var response = await Client.PostAsJsonAsync(Endpoint, request, CancellationToken.None);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var responseData = await response.Content.ReadFromJsonAsync<TenantSetupResponse>(cancellationToken: CancellationToken.None);

            responseData.Should().NotBeNull();
            responseData!.TenantId.Should().NotBeEmpty();
            responseData.UserId.Should().Be(owner.Id);
            responseData.TenantUsername.Should().Be(owner.Username);
            responseData.Role.Should().Be(TenantRole.Admin.ToString());
            responseData.TenantStatus.Should().Be(TenantStatus.Active.ToString());
            responseData.TenantName.Should().Be(tenantRequest.TenantName);
            responseData.TenantSlug.Should().Be(tenantRequest.Slug);            
            responseData.TenantOwnerEmail.Should().Be(tenantRequest.OwnerEmail);

            await using var context = CreateAuthDbContext();
            var savedTenant = await context.Tenants.SingleAsync(item => item.Id == responseData.TenantId, TestContext.Current.CancellationToken);
            savedTenant.Name.Should().Be(tenantRequest.TenantName);
            savedTenant.Slug.Should().Be(tenantRequest.Slug);
            savedTenant.Status.Should().Be(TenantStatus.Active);

            (await context.Users.CountAsync(TestContext.Current.CancellationToken)).Should().Be(userCount);
            var savedOwner = await context.Users.SingleAsync(user => user.Id == owner.Id, TestContext.Current.CancellationToken);
            savedOwner.Should().BeEquivalentTo(owner);
            var savedExistingMembership = await context.TenantMemberships.SingleAsync(item => item.Id == existingMembership.Id, TestContext.Current.CancellationToken);
            savedExistingMembership.TenantId.Should().Be(existingMembership.TenantId);
            savedExistingMembership.UserId.Should().Be(owner.Id);
            savedExistingMembership.Role.Should().Be(TenantRole.Member);
            savedExistingMembership.IsActive.Should().BeTrue();
            savedExistingMembership.JoinedAt.Should().Be(existingMembership.JoinedAt);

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
        public async Task Should_ReturnSameUnauthorizedResponseWithoutChanges_When_PasswordIsWrongOrOwnerIsInactive()
        {
            var invitation = InvitationFor(TenantRequestStatus.Provisioning, existingOwnerEmail);
            var wrongPassword = await PostSetupAsync(invitation.Id.ToString("N"), "incorrect-password");
            wrongPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            var wrongProblem = await wrongPassword.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken: TestContext.Current.CancellationToken);
            wrongProblem.Should().NotBeNull();
            await AssertSetupNotCompletedAsync(invitation);

            await using (var context = CreateAuthDbContext())
            {
                var owner = await context.Users.SingleAsync(user => user.Email == existingOwnerEmail, TestContext.Current.CancellationToken);
                owner.IsActive = false;
                await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            var inactive = await PostSetupAsync(invitation.Id.ToString("N"), existingOwnerPwd);
            inactive.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            var inactiveProblem = await inactive.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken: TestContext.Current.CancellationToken);
            inactiveProblem.Should().NotBeNull();
            inactiveProblem!.Title.Should().Be(wrongProblem!.Title);
            inactiveProblem.Detail.Should().Be(wrongProblem.Detail);
            await AssertSetupNotCompletedAsync(invitation);
            await using var verification = CreateAuthDbContext();
            (await verification.Users.SingleAsync(user => user.Email == existingOwnerEmail, TestContext.Current.CancellationToken)).IsActive.Should().BeFalse();
        }

        [Fact]
        public async Task Should_ReturnNotFoundWithoutChanges_When_CodeIsUnknown()
        {
            var invitation = InvitationFor(TenantRequestStatus.Provisioning, existingOwnerEmail);
            var code = Guid.NewGuid().ToString("N");

            var response = await PostSetupAsync(code, existingOwnerPwd);

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await response.Content.ReadAsStringAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().NotContain(code);
            await AssertSetupNotCompletedAsync(invitation);
        }

        [Theory]
        [InlineData(null, "password", "Code")]
        [InlineData("", "password", "Code")]
        [InlineData("   ", "password", "Code")]
        [InlineData("code", null, "Password")]
        [InlineData("code", "", "Password")]
        [InlineData("code", "   ", "Password")]
        public async Task Should_ReturnValidationProblemWithoutChanges_When_RequiredFieldIsMissing(string? code, string? password, string field)
        {
            var invitation = InvitationFor(TenantRequestStatus.Provisioning, existingOwnerEmail);

            var response = await PostSetupAsync(code, password);

            response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
            var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(cancellationToken: TestContext.Current.CancellationToken);
            problem.Should().NotBeNull();
            problem!.Errors.Should().ContainKey(field);
            await AssertSetupNotCompletedAsync(invitation);
        }

        [Fact]
        public async Task Should_ReturnConflictWithoutChanges_When_InvitationWasNotAccepted()
        {
            var invitation = InvitationFor(TenantRequestStatus.Provisioning, existingOwnerEmail);
            await using (var context = CreateAuthDbContext())
            {
                var savedInvitation = await context.TenantInvitations.SingleAsync(item => item.Id == invitation.Id, TestContext.Current.CancellationToken);
                context.Entry(savedInvitation).Property(item => item.AcceptedAt).CurrentValue = null;
                await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            var response = await PostSetupAsync(invitation.Id.ToString("N"), existingOwnerPwd);

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            await AssertSetupNotCompletedAsync(invitation);
            await using var verification = CreateAuthDbContext();
            (await verification.TenantInvitations.SingleAsync(item => item.Id == invitation.Id, TestContext.Current.CancellationToken)).AcceptedAt.Should().BeNull();
        }

        [Fact]
        public async Task Should_ReturnConflictWithoutChanges_When_OwnerDoesNotExist()
        {
            var invitation = InvitationFor(TenantRequestStatus.Provisioning, existingOwnerEmail);
            await using (var context = CreateAuthDbContext())
            {
                var owner = await context.Users.SingleAsync(user => user.Email == existingOwnerEmail, TestContext.Current.CancellationToken);
                owner.Email = "another-owner@example.com";
                await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            var response = await PostSetupAsync(invitation.Id.ToString("N"), existingOwnerPwd);

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            await AssertSetupNotCompletedAsync(invitation);
        }

        [Fact]
        public async Task Should_ReturnConflictWithoutChanges_When_SlugIsTaken()
        {
            var invitation = InvitationFor(TenantRequestStatus.Provisioning, existingOwnerEmail);
            var tenantRequest = _tenantRequests.Single(item => item.Id == invitation.TenantRequestId);
            var existingTenant = Tenant.Create("Other tenant", tenantRequest.Slug);
            await using (var context = CreateAuthDbContext())
            {
                context.Tenants.Add(existingTenant);
                await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            var response = await PostSetupAsync(invitation.Id.ToString("N"), existingOwnerPwd);

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            await AssertSetupNotCompletedAsync(invitation, existingTenant.Id);
        }

        [Fact]
        public async Task Should_ReturnConflictWithoutDuplicatingSetup_When_CodeWasAlreadyUsed()
        {
            var invitation = InvitationFor(TenantRequestStatus.Provisioning, existingOwnerEmail);
            var code = invitation.Id.ToString("N");
            var first = await PostSetupAsync(code, existingOwnerPwd);
            first.StatusCode.Should().Be(HttpStatusCode.OK);
            var setup = await first.Content.ReadFromJsonAsync<TenantSetupResponse>(cancellationToken: TestContext.Current.CancellationToken);
            setup.Should().NotBeNull();

            var retry = await PostSetupAsync(code, existingOwnerPwd);

            retry.StatusCode.Should().Be(HttpStatusCode.Conflict);
            await using var context = CreateAuthDbContext();
            (await context.Tenants.CountAsync(tenant => tenant.Id == setup!.TenantId, TestContext.Current.CancellationToken)).Should().Be(1);
            (await context.TenantMemberships.CountAsync(membership => membership.UserId == setup!.UserId, TestContext.Current.CancellationToken)).Should().Be(1);
            var savedRequest = await context.TenantRequests.SingleAsync(item => item.Id == invitation.TenantRequestId, TestContext.Current.CancellationToken);
            savedRequest.Status.Should().Be(TenantRequestStatus.Completed);
            savedRequest.TenantId.Should().Be(setup!.TenantId);
        }

        [Fact]
        public async Task Should_ReturnTooManyRequests_When_AuthLimitIsExceeded()
        {
            using var factory = new ProvisioningWebApplicationFactory(ConnectionString, RedisConnectionString)
                .WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["RateLimiting:AuthEndpointsPermitLimit"] = "2"
                    })));
            using var client = factory.CreateClient();
            var request = new ExistingOwnerTenantSetupRequest { Code = "unknown-code", Password = existingOwnerPwd };

            var first = await client.PostAsJsonAsync(Endpoint, request, TestContext.Current.CancellationToken);
            var second = await client.PostAsJsonAsync(Endpoint, request, TestContext.Current.CancellationToken);
            var third = await client.PostAsJsonAsync(Endpoint, request, TestContext.Current.CancellationToken);

            first.StatusCode.Should().Be(HttpStatusCode.NotFound);
            second.StatusCode.Should().Be(HttpStatusCode.NotFound);
            third.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        }

        private Task<HttpResponseMessage> PostSetupAsync(string? code, string? password) =>
            Client.PostAsJsonAsync(Endpoint, new ExistingOwnerTenantSetupRequest { Code = code!, Password = password! }, TestContext.Current.CancellationToken);

        private async Task AssertSetupNotCompletedAsync(TenantInvitation invitation, Guid? existingTenantId = null)
        {
            var tenantRequest = _tenantRequests.Single(item => item.Id == invitation.TenantRequestId);
            await using var context = CreateAuthDbContext();
            var savedRequest = await context.TenantRequests.SingleAsync(item => item.Id == tenantRequest.Id, TestContext.Current.CancellationToken);
            savedRequest.Status.Should().Be(TenantRequestStatus.Provisioning);
            savedRequest.TenantId.Should().BeNull();
            savedRequest.CompletedAt.Should().BeNull();
            var tenants = await context.Tenants.Where(item => item.Slug == tenantRequest.Slug).ToListAsync(TestContext.Current.CancellationToken);
            if (existingTenantId.HasValue)
            {
                tenants.Should().ContainSingle().Which.Id.Should().Be(existingTenantId.Value);
            }
            else
            {
                tenants.Should().BeEmpty();
            }
            (await context.TenantMemberships.CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
            (await context.Users.CountAsync(TestContext.Current.CancellationToken)).Should().Be(UserData.LoadUsersFromFile().Count);
        }
    }
}
