using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using NSubstitute;
using SmartInventory.Application.Common.Exceptions;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Features.Users.Commands.RegisterTenantUser;
using SmartInventory.Application.Features.Users.DTO;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.UnitTests.Users
{
    public class RegisterTenantUserCommandHandlerTests
    {
        private const string Password = "a-long-password";
        private static readonly Guid TenantId = Guid.NewGuid();
        private static readonly RegisterTenantUserCommand Command =
            new("Mary Manager", "mary.manager", "mary@contoso.com", Password, TenantRole.Manager);

        private readonly IAuthDbContext _db = Substitute.For<IAuthDbContext>();
        private readonly ITenantContext _tenantContext = Substitute.For<ITenantContext>();
        private readonly List<User> _addedUsers = [];
        private readonly List<TenantMembership> _addedMemberships = [];

        // The real hasher, so the tests prove that the password can be verified later.
        private readonly PasswordHasher<User> _hasher = new();

        public RegisterTenantUserCommandHandlerTests()
        {
            var users = MockDbSetHelper.CreateMockDbSet(new List<User>
            {
                User.CreateActive("Taken User", "taken.user", "taken@fabrikam.com", "hash")
            });
            var memberships = MockDbSetHelper.CreateMockDbSet(new List<TenantMembership>());
            users.When(set => set.Add(Arg.Any<User>())).Do(call => _addedUsers.Add(call.Arg<User>()));
            memberships.When(set => set.Add(Arg.Any<TenantMembership>())).Do(call => _addedMemberships.Add(call.Arg<TenantMembership>()));
            _db.Users.Returns(users);
            _db.TenantMemberships.Returns(memberships);
            _tenantContext.TenantId.Returns(TenantId);
        }

        [Theory]
        [InlineData(TenantRole.Manager)]
        [InlineData(TenantRole.Member)]
        public async Task Should_AddAnActiveUserAndMembershipInTheTenantOfTheCaller_When_AccountIsFree(TenantRole role)
        {
            var result = await Handle(Command with { Role = role });

            var user = _addedUsers.Should().ContainSingle().Which;
            user.IsActive.Should().BeTrue();
            user.Name.Should().Be(Command.Name);
            user.Username.Should().Be(Command.Username);
            user.Email.Should().Be(Command.Email);

            var membership = _addedMemberships.Should().ContainSingle().Which;
            membership.TenantId.Should().Be(TenantId);
            membership.UserId.Should().Be(user.Id);
            membership.Role.Should().Be(role);
            membership.IsActive.Should().BeTrue();

            result.Should().BeEquivalentTo(new TenantUserDto
            {
                UserId = user.Id,
                Name = Command.Name,
                Username = Command.Username,
                Email = Command.Email,
                Role = role
            });
        }

        [Fact]
        public async Task Should_StoreAHashOfThePassword_When_UserIsAdded()
        {
            await Handle(Command);

            var user = _addedUsers.Should().ContainSingle().Which;
            user.PasswordHash.Should().NotContain(Password);
            _hasher.VerifyHashedPassword(user, user.PasswordHash, Password).Should().Be(PasswordVerificationResult.Success);
        }

        [Theory]
        [InlineData("taken.user", "free@contoso.com", "username")]
        [InlineData("free.user", "taken@fabrikam.com", "email")]
        public async Task Should_ThrowConflictWithThePropertyAndNotItsValue_When_AccountIsTaken(string username, string email, string property)
        {
            var act = () => Handle(Command with { Username = username, Email = email });

            var exception = (await act.Should().ThrowAsync<UserConflictException>()).Which;
            exception.Property.Should().Be(property);
            exception.Message.Should().Contain(property).And.NotContain(username).And.NotContain(email);
            _addedUsers.Should().BeEmpty();
            _addedMemberships.Should().BeEmpty();
        }

        [Fact]
        public async Task Should_AddNothing_When_ThereIsNoTenantContext()
        {
            _tenantContext.TenantId.Returns(Guid.Empty);

            var act = () => Handle(Command);

            await act.Should().ThrowAsync<ArgumentException>();
            _addedUsers.Should().BeEmpty();
            _addedMemberships.Should().BeEmpty();
        }

        [Fact]
        public async Task Should_LogTheNameAndNotThePassword_When_CommandIsLogged()
        {
            var entries = await LoggingBehaviorRunner.LogEntriesOf<RegisterTenantUserCommand, TenantUserDto>(Command);

            entries.Should().Contain(entry => entry.Contains(nameof(RegisterTenantUserCommand)));
            entries.Should().NotContain(entry => entry.Contains(Password));
        }

        private Task<TenantUserDto> Handle(RegisterTenantUserCommand command) =>
            new RegisterTenantUserCommandHandler(_db, _hasher, _tenantContext).Handle(command, TestContext.Current.CancellationToken);
    }
}
