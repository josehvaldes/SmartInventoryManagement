using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using SmartInventory.API.Middleware;
using SmartInventory.Application.Common.Exceptions;
using Xunit;

namespace SmartInventory.UnitTests.Middleware
{
    public class GlobalExceptionHandlerTests
    {
        [Theory]
        [InlineData("username")]
        [InlineData("email")]
        public async Task Should_ReturnConflictWithTheFieldName_When_UserConflicts(string property)
        {
            var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);
            var context = new DefaultHttpContext();
            context.Response.Body = new MemoryStream();

            await handler.TryHandleAsync(context, new UserConflictException(property), TestContext.Current.CancellationToken);

            context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
            context.Response.ContentType.Should().Be("application/problem+json");
            context.Response.Body.Position = 0;
            using var body = await JsonDocument.ParseAsync(context.Response.Body, cancellationToken: TestContext.Current.CancellationToken);
            body.RootElement.GetProperty("field").GetString().Should().Be(property);
            body.RootElement.GetProperty("detail").GetString().Should().Contain(property);
        }
    }
}
