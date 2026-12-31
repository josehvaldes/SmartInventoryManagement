using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using SmartInventory.API.Controllers.V1;
using Xunit;

namespace SmartInventory.UnitTests.Auth
{
    public class EndpointPoliciesTests
    {
        // Names are literals on purpose: they are the contract in the feature 0008 spec.
        private static readonly Dictionary<string, string> ExpectedPolicies = new()
        {
            ["GET api/v1/products"] = "Member",
            ["GET api/v1/products/{id}"] = "Member",
            ["POST api/v1/products"] = "Operator",
            ["POST api/v1/products/upload"] = "Operator",
            ["POST api/v1/products/upload-url"] = "Operator",
            ["DELETE api/v1/products/{id}"] = "AdminOnly",
            ["GET api/v1/warehouses"] = "Member",
            ["GET api/v1/warehouses/{id}"] = "Member",
            ["POST api/v1/warehouses"] = "AdminOnly",
            ["DELETE api/v1/warehouses/{id}"] = "AdminOnly",
            ["POST api/v1/stocks/reduction"] = "Operator",
            ["GET api/v1/products/{id}/stock"] = "Member",
            ["GET api/v1/warehouses/{id}/stock"] = "Member",
            ["GET api/v1/stocks/low"] = "Member",
            ["POST api/v1/users"] = "AdminOnly",
        };

        private static readonly string[] AnonymousEndpoints =
        [
            "POST api/v1/auth/session",
            "POST api/v1/auth/refresh-token",
            "POST api/v1/auth/revoke",
            "GET api/versions",
        ];

        [Fact]
        public void Should_HaveANamedPolicyOrAllowAnonymous_When_ActionBelongsToAController()
        {
            var actions = GetActions();

            actions.Should().NotBeEmpty();
            actions.Where(action => !IsAnonymous(action) && GetPolicies(action).Count == 0)
                .Select(GetEndpoint)
                .Should().BeEmpty("a new endpoint must say which roles can use it");
        }

        [Fact]
        public void Should_RequireThePolicyOfTheSpec_When_EndpointIsNotAnonymous()
        {
            var policies = GetActions()
                .Where(action => !IsAnonymous(action))
                .ToDictionary(GetEndpoint, action => string.Join(", ", GetPolicies(action)));

            policies.Should().BeEquivalentTo(ExpectedPolicies);
        }

        [Fact]
        public void Should_BeOnlyTheSessionAndVersionEndpoints_When_EndpointIsAnonymous()
        {
            GetActions().Where(IsAnonymous).Select(GetEndpoint).Should().BeEquivalentTo(AnonymousEndpoints);
        }

        // The descriptors that MVC builds from the attributes, so the routes and the metadata are the real ones.
        private static IReadOnlyList<ActionDescriptor> GetActions()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddControllers().AddApplicationPart(typeof(ProductsController).Assembly);
            using var provider = services.BuildServiceProvider();

            return provider.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
                .Where(action => action.DisplayName!.Contains("SmartInventory.API"))
                .ToList();
        }

        private static bool IsAnonymous(ActionDescriptor action) =>
            action.EndpointMetadata.OfType<IAllowAnonymous>().Any();

        private static List<string> GetPolicies(ActionDescriptor action) =>
            action.EndpointMetadata.OfType<IAuthorizeData>()
                .Where(data => !string.IsNullOrWhiteSpace(data.Policy))
                .Select(data => data.Policy!)
                .ToList();

        // For example "DELETE api/v1/products/{id}".
        private static string GetEndpoint(ActionDescriptor action)
        {
            var method = action.ActionConstraints!.OfType<HttpMethodActionConstraint>().Single().HttpMethods.Single();
            var route = action.AttributeRouteInfo!.Template!
                .Replace("{version:apiVersion}", "1")
                .Replace(":guid", string.Empty)
                .ToLowerInvariant();
            return $"{method} {route}";
        }
    }
}
