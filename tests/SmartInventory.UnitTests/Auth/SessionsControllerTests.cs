using FluentAssertions;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartInventory.API.Controllers.V1;
using SmartInventory.Application.Features.Auth.Commands;
using SmartInventory.Contracts.Requests.Login;
using SmartInventory.Contracts.Responses.Auth;
using Xunit;

namespace SmartInventory.UnitTests.Auth
{
    public class SessionsControllerTests
    {
        private readonly IMediator _mediator = Substitute.For<IMediator>();
        private readonly DefaultHttpContext _httpContext = new();

        [Fact]
        public async Task Should_ReturnTheSessionAndSetTheCookie_When_TheTokenIsRefreshed()
        {
            var session = new LoginResponse("access-token", "john.doe", 900)
            {
                RawRefreshToken = "new-token",
                RefreshTokenExpiry = DateTime.UtcNow.AddDays(7)
            };
            SetResult(RefreshTokenResult.Refreshed(session));

            var response = await RefreshToken();

            response.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeSameAs(session);
            _httpContext.Response.Headers.SetCookie.ToString().Should().StartWith("refreshToken=new-token");
        }

        [Fact]
        public async Task Should_ThrowTheErrorOfAnInvalidTokenAndSetNoCookie_When_ReuseIsDetected()
        {
            SetResult(RefreshTokenResult.ReuseDetected);

            var act = RefreshToken;

            (await act.Should().ThrowAsync<UnauthorizedAccessException>())
                .Which.Message.Should().Be("Invalid or expired refresh token.");
            _httpContext.Response.Headers.SetCookie.Should().BeEmpty();
        }

        [Fact]
        public async Task Should_ReturnUnauthorizedProblem_When_TheCookieIsMissing()
        {
            var response = await RefreshTokenWithCookie(null);

            var problem = response.Should().BeOfType<ObjectResult>().Which.Value.Should().BeOfType<ProblemDetails>().Which;
            problem.Status.Should().Be(StatusCodes.Status401Unauthorized);
            problem.Detail.Should().Be("No refresh token provided.");
            await _mediator.DidNotReceive().Send(Arg.Any<RefreshTokenCommand>(), Arg.Any<CancellationToken>());
        }

        private void SetResult(RefreshTokenResult result) =>
            _mediator.Send(new RefreshTokenCommand("old-token"), Arg.Any<CancellationToken>()).Returns(result);

        private Task<IActionResult> RefreshToken() => RefreshTokenWithCookie("refreshToken=old-token");

        private Task<IActionResult> RefreshTokenWithCookie(string? cookie)
        {
            _httpContext.Request.Headers.Cookie = cookie;
            var controller = new SessionsController(_mediator, Substitute.For<IValidator<SessionRequest>>(), NullLogger<SessionsController>.Instance)
            {
                ControllerContext = new ControllerContext { HttpContext = _httpContext }
            };
            return controller.RefreshToken();
        }
    }
}
