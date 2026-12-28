using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using SmartInventory.Provisioning.API.Middleware;
using SmartInventory.Provisioning.Application.Common.Exceptions;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.Middleware
{
    public class GlobalExceptionHandlerTests
    {
        [Fact]
        public async Task Should_ReturnConflictWithFieldName_When_TenantSetupConflicts()
        {
            var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);
            var context = new DefaultHttpContext();
            context.Response.Body = new MemoryStream();

            await handler.TryHandleAsync(context, new TenantSetupConflictException("username"), CancellationToken.None);

            context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
            context.Response.Body.Position = 0;
            using var body = await JsonDocument.ParseAsync(context.Response.Body);
            body.RootElement.GetProperty("field").GetString().Should().Be("username");
        }
    }
}
