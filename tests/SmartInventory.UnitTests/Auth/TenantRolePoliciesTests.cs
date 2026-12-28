using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartInventory.API;
using Xunit;

namespace SmartInventory.UnitTests.Auth
{
    public class TenantRolePoliciesTests
    {
        private static readonly string[] Policies = ["AdminOnly", "Operator", "Member"];

        // Names are literals on purpose: they are the contract in the feature 0005 spec.
        [Theory]
        [InlineData("Admin", "AdminOnly", "Operator", "Member")]
        [InlineData("Manager", "Operator", "Member")]
        [InlineData("Member", "Member")]
        [InlineData("Unknown")]
        public async Task Should_GrantOnlyThePoliciesOfTheTenantRole_When_UserHasTenantRole(string role, params string[] expectedPolicies)
        {
            var granted = await GetGrantedPolicies(new Claim("tenantrole", role));

            granted.Should().BeEquivalentTo(expectedPolicies);
        }

        [Fact]
        public async Task Should_DenyEveryPolicy_When_UserHasOnlyAGlobalRoleClaim()
        {
            var granted = await GetGrantedPolicies(new Claim(ClaimTypes.Role, "Admin"));

            granted.Should().BeEmpty();
        }

        private static async Task<List<string>> GetGrantedPolicies(Claim claim)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["JwtSettings:Secret"] = "unit-test-signing-key-with-enough-length",
                    ["JwtSettings:Issuer"] = "test-issuer",
                    ["JwtSettings:Audience"] = "test-audience"
                })
                .Build();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddAuthenticationServices(configuration);
            await using var provider = services.BuildServiceProvider();
            var authorizationService = provider.GetRequiredService<IAuthorizationService>();
            var user = new ClaimsPrincipal(new ClaimsIdentity([claim], "Test"));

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
