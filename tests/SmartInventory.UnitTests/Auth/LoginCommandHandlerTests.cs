using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartInventory.Application.Common.Exceptions;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Tenants;
using SmartInventory.Application.Features.Auth.Commands;
using SmartInventory.Contracts.Responses.Auth;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Identity.Abstractions.Security;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.UnitTests.Auth
{
    public class LoginCommandHandlerTests
    {
        private const string Username = "john.doe";
        private const string Password = "correct-password";
        private const string RawRefreshToken = "raw-refresh-token";
        private static readonly DateTime RefreshTokenExpiry = DateTime.UtcNow.AddDays(7);

        private readonly IAuthDbContext _db = Substitute.For<IAuthDbContext>();
        private readonly IJwtTokenService _jwt = Substitute.For<IJwtTokenService>();
        private readonly ITenantContext _tenantContext = Substitute.For<ITenantContext>();

        // The real hasher, so the tests prove that the password itself is checked.
        private readonly PasswordHasher<User> _hasher = new();
        private readonly User _user;
        private readonly Tenant _tenant = SessionTestData.CreateTenant("contoso");

        public LoginCommandHandlerTests()
        {
            _user = User.CreateActive("John Doe", Username, "john@contoso.com", _hasher.HashPassword(null!, Password));
            // Another account, to check that the user is found by the username.
            var other = User.CreateActive("Jane Other", "jane.other", "jane@other.com", _hasher.HashPassword(null!, "other-password"));
            var users = MockDbSetHelper.CreateMockDbSet(new List<User> { other, _user });
            var refreshTokens = MockDbSetHelper.CreateMockDbSet(new List<RefreshToken>());
            _db.Users.Returns(users);
            _db.RefreshTokens.Returns(refreshTokens);
            SetMemberships(SessionTestData.CreateMembership(_tenant, _user));

            _tenantContext.ResolvedTenantId.Returns(_tenant.Id);
            _jwt.GenerateRefreshToken().Returns((RawRefreshToken, RefreshTokenExpiry));
            _jwt.AccessTokenExpirySeconds.Returns(900);
        }

        [Fact]
        public async Task Should_ReturnTheTokensAndAddOneRefreshToken_When_CredentialsAndMembershipAreValid()
        {
            _jwt.GenerateAccessToken(_user, Arg.Is<TenantMembership>(membership => membership.TenantId == _tenant.Id)).Returns("access-token");

            var response = await Handle();

            response.AccessToken.Should().Be("access-token");
            response.Username.Should().Be(Username);
            response.ExpiresIn.Should().Be(900);
            response.RawRefreshToken.Should().Be(RawRefreshToken);
            response.RefreshTokenExpiry.Should().Be(RefreshTokenExpiry);
            _db.RefreshTokens.Received(1).Add(Arg.Is<RefreshToken>(token =>
                token.UserId == _user.Id && token.ExpiresAt == RefreshTokenExpiry && !token.IsRevoked));
        }

        [Fact]
        public async Task Should_StoreTheHashTheTenantAndANewFamily_When_TheRefreshTokenIsAdded()
        {
            var added = new List<RefreshToken>();
            _db.RefreshTokens.When(tokens => tokens.Add(Arg.Any<RefreshToken>())).Do(call => added.Add(call.Arg<RefreshToken>()));

            await Handle();
            await Handle();

            added.Should().HaveCount(2).And.AllSatisfy(token =>
            {
                token.TokenHash.Should().Be(Hash.ComputeSha256Hash(RawRefreshToken));
                token.TenantId.Should().Be(_tenant.Id);
                token.FamilyId.Should().NotBeEmpty();
            });
            added.Select(token => token.FamilyId).Should().OnlyHaveUniqueItems("each login starts a family");
        }

        [Fact]
        public async Task Should_ThrowTheSameUnauthorizedError_When_UsernameIsUnknownOrPasswordIsWrongOrUserIsInactive()
        {
            var unknownUsername = () => Handle(username: "unknown");
            var wrongPassword = () => Handle(password: "wrong-password");
            var inactiveUser = () => Handle();

            var messages = new List<string>
            {
                (await unknownUsername.Should().ThrowAsync<UnauthorizedAccessException>()).Which.Message,
                (await wrongPassword.Should().ThrowAsync<UnauthorizedAccessException>()).Which.Message
            };
            _user.IsActive = false;
            messages.Add((await inactiveUser.Should().ThrowAsync<UnauthorizedAccessException>()).Which.Message);

            messages.Should().AllBe("Invalid credentials");
            AssertNoTokenIssued();
        }

        [Theory]
        [InlineData("none")]
        [InlineData("inactive")]
        [InlineData("suspended tenant")]
        [InlineData("tenant not resolved")]
        public async Task Should_ThrowAccessDenied_When_UserHasNoActiveMembershipInTheTenant(string scenario)
        {
            switch (scenario)
            {
                case "none":
                    // A membership in another tenant must not be enough.
                    SetMemberships(SessionTestData.CreateMembership(SessionTestData.CreateTenant("fabrikam"), _user));
                    break;
                case "inactive":
                    SetMemberships(SessionTestData.CreateMembership(_tenant, _user, isActive: false));
                    break;
                case "suspended tenant":
                    _tenant.UpdateStatus(TenantStatus.Suspended);
                    break;
                case "tenant not resolved":
                    _tenantContext.ResolvedTenantId.Returns(Guid.Empty);
                    break;
            }

            var act = () => Handle();

            var exception = (await act.Should().ThrowAsync<TenantException>()).Which;
            exception.StatusCode.Should().Be(403);
            exception.ErrorCode.Should().Be(TenantErrorCodes.AccessDenied);
            AssertNoTokenIssued();
        }

        [Fact]
        public async Task Should_UseTheMembershipOfTheResolvedTenant_When_UserBelongsToTwoTenants()
        {
            var otherTenant = SessionTestData.CreateTenant("fabrikam");
            SetMemberships(
                SessionTestData.CreateMembership(_tenant, _user, TenantRole.Member),
                SessionTestData.CreateMembership(otherTenant, _user, TenantRole.Admin));

            await Handle();
            _tenantContext.ResolvedTenantId.Returns(otherTenant.Id);
            await Handle();

            Received.InOrder(() =>
            {
                _jwt.GenerateAccessToken(_user, Arg.Is<TenantMembership>(m => m.TenantId == _tenant.Id && m.Role == TenantRole.Member));
                _jwt.GenerateAccessToken(_user, Arg.Is<TenantMembership>(m => m.TenantId == otherTenant.Id && m.Role == TenantRole.Admin));
            });
        }

        private Task<LoginResponse> Handle(string username = Username, string password = Password) =>
            new LoginCommandHandler(_db, _jwt, _hasher, _tenantContext, NullLogger<LoginCommandHandler>.Instance)
                .Handle(new LoginCommand(username, password), TestContext.Current.CancellationToken);

        private void SetMemberships(params TenantMembership[] memberships)
        {
            var set = MockDbSetHelper.CreateMockDbSet(memberships.ToList());
            _db.TenantMemberships.Returns(set);
        }

        private void AssertNoTokenIssued()
        {
            _db.RefreshTokens.DidNotReceive().Add(Arg.Any<RefreshToken>());
            _jwt.DidNotReceive().GenerateAccessToken(Arg.Any<User>(), Arg.Any<TenantMembership>());
        }
    }
}
