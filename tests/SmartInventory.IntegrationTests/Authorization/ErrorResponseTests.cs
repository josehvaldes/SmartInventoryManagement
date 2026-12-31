using FluentAssertions;
using SmartInventory.Application.Common.Tenants;
using SmartInventory.Domain.Enums;
using SmartInventory.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace SmartInventory.IntegrationTests.Authorization
{
    // Feature 0008, section 7. The pipeline writes these bodies, so the unit tests cannot check them.
    [Collection("Integration")]
    public class ErrorResponseTests(IntegrationTestFixture fixture) : IntegrationTest(fixture)
    {
        private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token)
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.Authorization = new("Bearer", token);
            request.Headers.Add("X-Tenant-Slug", "legacy-tenant");
            return await Client.SendAsync(request, TestContext.Current.CancellationToken);
        }

        private static async Task<JsonDocument> ReadProblemAsync(HttpResponseMessage response)
        {
            (response.Content.Headers.ContentType?.MediaType).Should().Be("application/problem+json");
            var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: TestContext.Current.CancellationToken);
            document.Should().NotBeNull();
            document!.RootElement.GetProperty("status").GetInt32().Should().Be((int)response.StatusCode);
            return document;
        }

        [Fact]
        public async Task Should_ReturnProblemDetails_When_TokenIsInvalid()
        {
            using var response = await SendAsync(HttpMethod.Get, "/api/v1/products", TestAuthHandler.InvalidToken);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            using var problem = await ReadProblemAsync(response);
            problem.RootElement.GetProperty("title").GetString().Should().Be("Unauthorized");
        }

        [Fact]
        public async Task Should_ReturnProblemDetailsWithoutErrorCode_When_RoleIsNotEnough()
        {
            var memberId = (await AddUserAsync(TenantRole.Member)).Id;
            var product = await AddProductAsync("ERROR-ROLE");

            using var response = await SendAsync(HttpMethod.Delete, $"/api/v1/products/{product.Id}",
                TestAuthHandler.UserToken(memberId, TenantRole.Member));

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            using var problem = await ReadProblemAsync(response);
            problem.RootElement.GetProperty("title").GetString().Should().Be("Forbidden");
            problem.RootElement.TryGetProperty("errorCode", out _).Should().BeFalse();
        }

        [Fact]
        public async Task Should_ReturnProblemDetailsWithErrorCode_When_UserHasNoMembership()
        {
            using var response = await SendAsync(HttpMethod.Get, "/api/v1/products", TestAuthHandler.NoMembershipToken);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            using var problem = await ReadProblemAsync(response);
            problem.RootElement.GetProperty("errorCode").GetString().Should().Be(TenantErrorCodes.AccessDenied);
        }
    }
}
