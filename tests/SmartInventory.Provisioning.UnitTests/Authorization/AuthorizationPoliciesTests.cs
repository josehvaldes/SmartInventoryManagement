using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartInventory.Provisioning.API;
using System.Security.Claims;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.Authorization
{
    public class AuthorizationPoliciesTests
    {
        private static readonly string[] Policies =
            ["CanAccessApiHealth", "CanAccessHangfire", "CanManageInvitations", "CanReviewTenantRequest", "CanAccessProvisioning"];

        // Names are literals on purpose: they are a contract with Entra ID and the feature spec.
        [Theory]
        [InlineData("PlatformAdmin", "CanAccessApiHealth", "CanAccessHangfire", "CanManageInvitations", "CanReviewTenantRequest", "CanAccessProvisioning")]
        [InlineData("PlatformOperator", "CanAccessHangfire", "CanManageInvitations", "CanAccessProvisioning")]
        [InlineData("InvitationApprover", "CanManageInvitations", "CanReviewTenantRequest", "CanAccessProvisioning")]
        public async Task Should_GrantOnlyThePoliciesOfTheRole_When_UserHasOneRole(string role, params string[] expectedPolicies)
        {
            var granted = await GetGrantedPolicies(role);

            granted.Should().BeEquivalentTo(expectedPolicies);
        }

        [Theory]
        [InlineData()]
        [InlineData("UnknownRole")]
        public async Task Should_DenyEveryPolicy_When_UserHasNoProvisioningRole(params string[] roles)
        {
            var granted = await GetGrantedPolicies(roles);

            granted.Should().BeEmpty();
        }

        private static async Task<List<string>> GetGrantedPolicies(params string[] roles)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddAuthorizationConfiguration(new ConfigurationBuilder().Build());
            await using var provider = services.BuildServiceProvider();
            var authorizationService = provider.GetRequiredService<IAuthorizationService>();
            var user = new ClaimsPrincipal(new ClaimsIdentity(roles.Select(role => new Claim(ClaimTypes.Role, role)), "Test"));

            var granted = new List<string>();
            foreach (var policy in Policies)
            {
                if ((await authorizationService.AuthorizeAsync(user, policy)).Succeeded)
                {
                    granted.Add(policy);
                }
            }
            return granted;
        }
    }
}
