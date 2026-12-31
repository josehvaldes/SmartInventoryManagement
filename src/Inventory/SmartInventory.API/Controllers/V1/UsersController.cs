using Asp.Versioning;
using FluentValidation;
using Mapster;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartInventory.API.Conventions;
using SmartInventory.API.Extensions;
using SmartInventory.API.Utils;
using SmartInventory.Application.Features.Users.Commands.RegisterTenantUser;
using SmartInventory.Contracts.Requests.Users;
using SmartInventory.Contracts.Responses.Users;
using SmartInventory.Domain.Enums;

namespace SmartInventory.API.Controllers.V1
{
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    [ApiVersion("1.0")]
    public class UsersController(IMediator mediator,
        ILogger<UsersController> logger,
        IValidator<RegisterTenantUserRequest> registerUserValidator
        ) : ControllerBase
    {
        /// <summary>
        /// Creates a user with the Manager or Member role in the tenant of the caller.
        /// </summary>
        [HttpPost]
        [EnableRateLimiting("WriteOperations")]
        [Authorize(Policy = PolicyConstants.AdminPolicy)]
        [ProducesResponseType(typeof(TenantUserResponse), StatusCodes.Status201Created)]
        [ProducesProblem(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> RegisterUser(RegisterTenantUserRequest request)
        {
            // The request holds a password: never log it.
            (await registerUserValidator.ValidateAsync(request)).ThrowIfInvalid();

            var command = new RegisterTenantUserCommand(
                request.Name,
                request.Username,
                request.Email,
                request.Password,
                Enum.Parse<TenantRole>(request.Role, ignoreCase: true));

            var user = await mediator.Send(command);
            logger.LogInformation("User {UserId} was added to the tenant with the role {Role}.", user.UserId, user.Role);

            // No Location header: no endpoint returns a user.
            return StatusCode(StatusCodes.Status201Created, user.Adapt<TenantUserResponse>());
        }
    }
}
