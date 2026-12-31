using System.Text.Json;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartInventory.API.Controllers.V1;
using SmartInventory.API.Validators;
using SmartInventory.Application.Common.Exceptions;
using SmartInventory.Application.Features.Users.Commands.RegisterTenantUser;
using SmartInventory.Application.Features.Users.DTO;
using SmartInventory.Contracts.Requests.Users;
using SmartInventory.Contracts.Responses.Users;
using SmartInventory.Domain.Enums;
using Xunit;

namespace SmartInventory.UnitTests.Users
{
    public class UsersControllerTests
    {
        private const string Password = "a-long-password";
        private readonly IMediator _mediator = Substitute.For<IMediator>();

        [Fact]
        public async Task Should_ReturnCreatedWithTheUserAndNotThePassword_When_RequestIsValid()
        {
            var userId = Guid.NewGuid();
            var command = new RegisterTenantUserCommand("Mary Member", "mary.member", "mary@contoso.com", Password, TenantRole.Member);
            _mediator.Send(command, Arg.Any<CancellationToken>()).Returns(new TenantUserDto
            {
                UserId = userId,
                Name = command.Name,
                Username = command.Username,
                Email = command.Email,
                Role = command.Role
            });

            var response = await RegisterUser(role: "member");

            var result = response.Should().BeOfType<ObjectResult>().Which;
            result.StatusCode.Should().Be(201);
            result.Value.Should().BeEquivalentTo(new TenantUserResponse
            {
                UserId = userId,
                Name = "Mary Member",
                Username = "mary.member",
                Email = "mary@contoso.com",
                Role = "Member"
            });
            JsonSerializer.Serialize(result.Value).Should().NotContain(Password);
        }

        [Fact]
        public async Task Should_ThrowValidationErrorAndSendNothing_When_RoleIsAdmin()
        {
            var act = () => RegisterUser(role: "Admin");

            (await act.Should().ThrowAsync<ValidationException>()).Which.Errors.Should().ContainKey("Role");
            _mediator.ReceivedCalls().Should().BeEmpty();
        }

        private Task<IActionResult> RegisterUser(string role) =>
            new UsersController(_mediator, NullLogger<UsersController>.Instance, new RegisterTenantUserRequestValidator())
                .RegisterUser(new RegisterTenantUserRequest
                {
                    Name = "Mary Member",
                    Username = "mary.member",
                    Email = "mary@contoso.com",
                    Password = Password,
                    Role = role
                });
    }
}
