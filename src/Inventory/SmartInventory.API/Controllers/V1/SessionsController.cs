using Asp.Versioning;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartInventory.API.Conventions;
using SmartInventory.API.Extensions;
using SmartInventory.Application.Features.Auth.Commands;
using SmartInventory.Contracts.Requests.Login;
using SmartInventory.Contracts.Responses.Auth;

namespace SmartInventory.API.Controllers.V1
{
    [ApiController]
    [EnableCors("StrictCors")]
    [Route("api/v{version:apiVersion}/auth")]
    [ApiVersion("1.0")]
    public class SessionsController(IMediator mediator,
        IValidator<SessionRequest> loginValidator,
        ILogger<SessionsController> logger) : ControllerBase
    {
        private const string RefreshTokenCookieName = "refreshToken";

        /// <summary>
        /// OAuth-style token endpoint: validates credentials, returns an access token in the
        /// response body and a refresh token in an HttpOnly Secure cookie (not accessible to JS).
        /// </summary>
        [HttpPost("session")]
        [AllowAnonymous]
        [EnableRateLimiting("AuthEndpoints")]
        [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
        [ProducesProblem(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Session(SessionRequest request)
        {
            var validationResult = await loginValidator.ValidateAsync(request);
            validationResult.ThrowIfInvalid();

            logger.LogInformation("Login attempt for user: {Username}", request.Username);
            var response = await mediator.Send(new LoginCommand(request.Username, request.Password));

            SetRefreshTokenCookie(response.RawRefreshToken!, response.RefreshTokenExpiry);

            return Ok(response);
        }

        /// <summary>
        /// Issues a new access token using the refresh token stored in the HttpOnly cookie.
        /// Implements refresh token rotation: the old refresh token is revoked and a new one is issued.
        /// The tenant is the one of the refresh token; a slug of another tenant is rejected.
        /// </summary>
        [HttpPost("refresh-token")]
        [AllowAnonymous]
        [EnableRateLimiting("AuthEndpoints")]
        [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
        [ProducesProblem(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> RefreshToken()
        {
            var refreshToken = Request.Cookies[RefreshTokenCookieName];
            if (string.IsNullOrWhiteSpace(refreshToken))
                return Problem(detail: "No refresh token provided.", statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized");

            var result = await mediator.Send(new RefreshTokenCommand(refreshToken));

            // Thrown here and not in the handler: the revocation of the token family is already saved.
            if (result.Outcome == RefreshTokenOutcome.ReuseDetected)
                throw new UnauthorizedAccessException(RefreshTokenCommandHandler.InvalidTokenMessage);

            var session = result.Session!;
            SetRefreshTokenCookie(session.RawRefreshToken!, session.RefreshTokenExpiry);

            return Ok(session);
        }

        /// <summary>
        /// Revokes the refresh token stored in the cookie (logout).
        /// Clears the HttpOnly cookie on the client.
        /// </summary>
        [HttpPost("revoke")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> Revoke()
        {
            var refreshToken = Request.Cookies[RefreshTokenCookieName];
            if (!string.IsNullOrWhiteSpace(refreshToken))
                await mediator.Send(new RevokeTokenCommand(refreshToken));

            Response.Cookies.Delete(RefreshTokenCookieName);
            logger.LogInformation("User logged out, refresh token revoked.");
            return NoContent();
        }

        // ── helpers ──────────────────────────────────────────────────────────

        private void SetRefreshTokenCookie(string token, DateTime expires)
        {
            Response.Cookies.Append(RefreshTokenCookieName, token, new CookieOptions
            {
                HttpOnly = true,          // not accessible to JavaScript — prevents XSS token theft
                Secure = true,            // only sent over HTTPS
                SameSite = SameSiteMode.Strict, // CSRF protection
                Expires = expires
            });
        }
    }
}
