using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using SmartInventory.Provisioning.Contracts;
using SmartInventory.Provisioning.Contracts.Responses;
using SmartInventory.Provisioning.IntegrationTests.Data;
using SmartInventory.Provisioning.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace SmartInventory.Provisioning.IntegrationTests.WhoAmI
{
    [Collection("Integration")]
    public class GetWhoAmITests(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {
        protected override async Task SeedDataAsync(SqlConnection connection)
        {
            // Seed data for the WhoAmI endpoint if necessary.
        }

        [Fact]
        public async Task GetWhoAmI_ReturnsOkResponse()
        {
            AddDefaultAuthorizationHeader();
            var response = await Client.GetAsync("/api/v1/whoami", CancellationToken.None);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var whoAmIResponse = await response.Content.ReadFromJsonAsync<WhoAmIResponse>(CancellationToken.None);
            whoAmIResponse.Should().NotBeNull();
            whoAmIResponse!.User.Should().NotBeNull();
            whoAmIResponse!.User!.Id.Should().NotBeNullOrEmpty();

            whoAmIResponse.Roles.Should().NotBeNull();
            whoAmIResponse.Roles.Should().Contain("PlatformAdmin");
        }

        [Fact]
        public async Task Should_ReturnUnauthorized_When_AuthorizationIsMissing()
        {
            var response = await Client.GetAsync("/api/v1/whoami", CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task Should_ReturnUnauthorized_When_TokenIsInvalid()
        {
            Client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", TestAuthHandler.InvalidToken);

            var response = await Client.GetAsync("/api/v1/whoami", CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task Should_ReturnJsonContent_When_UserIsAuthenticated()
        {
            AddDefaultAuthorizationHeader();

            var response = await Client.GetAsync("/api/v1/whoami", CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
        }

        [Fact]
        public async Task Should_ReturnUserFromTokenClaims_When_UserIsAuthenticated()
        {
            AddDefaultAuthorizationHeader();

            var response = await Client.GetAsync("/api/v1/whoami", CancellationToken.None);
            var whoAmIResponse = await response.Content.ReadFromJsonAsync<WhoAmIResponse>(CancellationToken.None);

            whoAmIResponse.Should().NotBeNull();
            whoAmIResponse!.User.Id.Should().Be("11111111-1111-1111-1111-111111111111");
            whoAmIResponse.User.DisplayName.Should().Be("Test User");
            // The test token has no email or preferred_username claim.
            whoAmIResponse.User.Email.Should().BeNull();
        }

        [Fact]
        public async Task Should_ReturnOnlyProvisioningRoles_When_UserIsAuthenticated()
        {
            AddDefaultAuthorizationHeader();

            var response = await Client.GetAsync("/api/v1/whoami", CancellationToken.None);
            var whoAmIResponse = await response.Content.ReadFromJsonAsync<WhoAmIResponse>(CancellationToken.None);

            whoAmIResponse.Should().NotBeNull();
            whoAmIResponse!.Roles.Should().Equal("PlatformAdmin");
        }

        [Fact]
        public async Task Should_ReturnAllCapabilitiesSorted_When_UserIsPlatformAdmin()
        {
            AddDefaultAuthorizationHeader();

            var response = await Client.GetAsync("/api/v1/whoami", CancellationToken.None);
            var whoAmIResponse = await response.Content.ReadFromJsonAsync<WhoAmIResponse>(CancellationToken.None);

            whoAmIResponse.Should().NotBeNull();
            whoAmIResponse!.Capabilities.Should().Equal(
                "hangfire.access",
                "invitations.manage",
                "tenant-requests.review");
        }

        [Theory]
        [InlineData("PlatformOperator", new[] { "hangfire.access", "invitations.manage" })]
        [InlineData("InvitationApprover", new[] { "invitations.manage", "tenant-requests.review" })]
        public async Task Should_ReturnCapabilitiesOfTheRole_When_UserHasASingleRole(string role, string[] expectedCapabilities)
        {
            AddAuthorizationHeaderWithRoles(role);

            var response = await Client.GetAsync("/api/v1/whoami", CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var whoAmIResponse = await response.Content.ReadFromJsonAsync<WhoAmIResponse>(CancellationToken.None);
            whoAmIResponse!.Roles.Should().Equal(role);
            whoAmIResponse.Capabilities.Should().Equal(expectedCapabilities);
        }

        [Fact]
        public async Task Should_ReturnSortedRolesAndMergedCapabilities_When_UserHasSeveralRoles()
        {
            AddAuthorizationHeaderWithRoles("PlatformOperator", "InvitationApprover");

            var whoAmIResponse = await Client.GetFromJsonAsync<WhoAmIResponse>("/api/v1/whoami", CancellationToken.None);

            whoAmIResponse!.Roles.Should().Equal("InvitationApprover", "PlatformOperator");
            whoAmIResponse.Capabilities.Should().Equal(
                "hangfire.access",
                "invitations.manage",
                "tenant-requests.review");
        }

        [Fact]
        public async Task Should_IgnoreNonProvisioningRoles_When_UserAlsoHasProvisioningRole()
        {
            AddAuthorizationHeaderWithRoles("SomeOtherRole", "InvitationApprover");

            var whoAmIResponse = await Client.GetFromJsonAsync<WhoAmIResponse>("/api/v1/whoami", CancellationToken.None);

            whoAmIResponse!.Roles.Should().Equal("InvitationApprover");
        }

        [Fact]
        public async Task Should_ReturnForbidden_When_UserHasNoRoles()
        {
            AddAuthorizationHeaderWithRoles();

            var response = await Client.GetAsync("/api/v1/whoami", CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Should_ReturnForbidden_When_UserHasOnlyNonProvisioningRoles()
        {
            AddAuthorizationHeaderWithRoles("SomeOtherRole");

            var response = await Client.GetAsync("/api/v1/whoami", CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Should_UseCamelCasePropertyNames_When_ResponseIsSerialized()
        {
            AddDefaultAuthorizationHeader();

            var response = await Client.GetAsync("/api/v1/whoami", CancellationToken.None);
            using var json = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(CancellationToken.None),
                cancellationToken: CancellationToken.None);

            json.RootElement.TryGetProperty("user", out var user).Should().BeTrue();
            user.TryGetProperty("id", out _).Should().BeTrue();
            user.TryGetProperty("displayName", out _).Should().BeTrue();
            json.RootElement.TryGetProperty("roles", out _).Should().BeTrue();
            json.RootElement.TryGetProperty("capabilities", out _).Should().BeTrue();
        }

        [Fact]
        public async Task Should_ReturnSameResponse_When_CalledTwice()
        {
            AddDefaultAuthorizationHeader();

            var first = await Client.GetFromJsonAsync<WhoAmIResponse>("/api/v1/whoami", CancellationToken.None);
            var second = await Client.GetFromJsonAsync<WhoAmIResponse>("/api/v1/whoami", CancellationToken.None);

            second.Should().BeEquivalentTo(first);
        }
    }
}
