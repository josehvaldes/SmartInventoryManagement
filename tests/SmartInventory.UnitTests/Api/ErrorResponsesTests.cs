using System.Text.Json;
using System.Threading.RateLimiting;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SmartInventory.API;
using SmartInventory.API.Controllers.V1;
using SmartInventory.API.Conventions;
using Xunit;

namespace SmartInventory.UnitTests.Api
{
    public class ErrorResponsesTests
    {
        // Literals on purpose: they are the contract in the feature 0008 spec.
        private static readonly Dictionary<string, int[]> ExpectedErrors = new()
        {
            ["GET api/versions"] = [400, 403, 404, 429, 500],
            ["POST api/v1/auth/session"] = [400, 401, 403, 404, 422, 429, 500],
            ["POST api/v1/auth/refresh-token"] = [400, 401, 403, 404, 429, 500],
            ["POST api/v1/auth/revoke"] = [400, 403, 404, 429, 500],
            ["POST api/v1/users"] = [400, 401, 403, 404, 409, 422, 429, 500],
            ["GET api/v1/products"] = [400, 401, 403, 404, 422, 429, 500],
            ["GET api/v1/products/{id}"] = [400, 401, 403, 404, 429, 500],
            ["GET api/v1/products/{id}/stock"] = [400, 401, 403, 404, 429, 500],
            ["POST api/v1/products"] = [400, 401, 403, 404, 422, 429, 500],
            ["POST api/v1/products/upload"] = [400, 401, 403, 404, 422, 429, 500, 503],
            ["POST api/v1/products/upload-url"] = [400, 401, 403, 404, 422, 429, 500, 503],
            ["DELETE api/v1/products/{id}"] = [400, 401, 403, 404, 429, 500],
            ["GET api/v1/warehouses"] = [400, 401, 403, 404, 422, 429, 500],
            ["GET api/v1/warehouses/{id}"] = [400, 401, 403, 404, 429, 500],
            ["GET api/v1/warehouses/{id}/stock"] = [400, 401, 403, 404, 422, 429, 500],
            ["POST api/v1/warehouses"] = [400, 401, 403, 404, 422, 429, 500],
            ["DELETE api/v1/warehouses/{id}"] = [400, 401, 403, 404, 429, 500],
            ["GET api/v1/stocks/low"] = [400, 401, 403, 404, 422, 429, 500],
            ["POST api/v1/stocks/reduction"] = [400, 401, 403, 404, 422, 429, 500],
        };

        [Fact]
        public void Should_DeclareTheErrorsOfTheSpec_When_ActionBelongsToAController()
        {
            var errors = GetActions().ToDictionary(
                GetEndpoint, action => GetErrors(action).Select(error => error.StatusCode).Order().ToArray());

            errors.Should().BeEquivalentTo(ExpectedErrors);
        }

        [Fact]
        public void Should_DescribeTheInvalidFields_When_ErrorIsAValidationError()
        {
            var errors = GetActions().SelectMany(GetErrors).ToList();

            errors.Where(error => error.StatusCode == StatusCodes.Status422UnprocessableEntity)
                .Should().NotBeEmpty().And.OnlyContain(error => error.Type == typeof(ValidationProblemDetails));
            errors.Where(error => error.StatusCode is not (StatusCodes.Status400BadRequest or StatusCodes.Status422UnprocessableEntity))
                .Should().OnlyContain(error => error.Type == typeof(ProblemDetails));
        }

        [Fact]
        public async Task Should_ReturnProblemDetailsWithTheRetryTime_When_RequestIsRateLimited()
        {
            var services = new ServiceCollection();
            services.AddRateLimiterConfig(new ConfigurationBuilder().Build());
            await using var provider = services.BuildServiceProvider();
            var options = provider.GetRequiredService<IOptions<RateLimiterOptions>>().Value;
            var context = new DefaultHttpContext { RequestServices = provider };
            context.Response.Body = new MemoryStream();
            using var lease = new RejectedLease(TimeSpan.FromSeconds(12));

            await options.OnRejected!(new OnRejectedContext { HttpContext = context, Lease = lease }, TestContext.Current.CancellationToken);

            context.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
            context.Response.ContentType.Should().Be("application/problem+json");
            context.Response.Headers.RetryAfter.ToString().Should().Be("12");
            context.Response.Body.Position = 0;
            using var body = await JsonDocument.ParseAsync(context.Response.Body, cancellationToken: TestContext.Current.CancellationToken);
            body.RootElement.GetProperty("title").GetString().Should().Be("Too Many Requests");
            body.RootElement.GetProperty("status").GetInt32().Should().Be(429);
            body.RootElement.GetProperty("retryAfterSeconds").GetInt32().Should().Be(12);
        }

        // The descriptors that MVC builds with the convention, so the routes and the filters are the real ones.
        private static IReadOnlyList<ActionDescriptor> GetActions()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddControllers(options => options.Conventions.Add(new ErrorResponsesConvention()))
                .AddApplicationPart(typeof(ProductsController).Assembly);
            using var provider = services.BuildServiceProvider();

            return provider.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
                .Where(action => action.DisplayName!.Contains("SmartInventory.API"))
                .ToList();
        }

        private static IEnumerable<ProducesProblemAttribute> GetErrors(ActionDescriptor action) =>
            action.FilterDescriptors.Select(descriptor => descriptor.Filter).OfType<ProducesProblemAttribute>();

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

        private sealed class RejectedLease(TimeSpan retryAfter) : RateLimitLease
        {
            public override bool IsAcquired => false;

            public override IEnumerable<string> MetadataNames => [MetadataName.RetryAfter.Name];

            public override bool TryGetMetadata(string metadataName, out object? metadata)
            {
                metadata = retryAfter;
                return metadataName == MetadataName.RetryAfter.Name;
            }
        }
    }
}
