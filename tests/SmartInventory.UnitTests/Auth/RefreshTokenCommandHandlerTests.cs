using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Features.Auth.Commands;
using SmartInventory.Contracts.Responses.Auth;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.UnitTests.Auth
{
    public class RefreshTokenCommandHandlerTests
    {
        private const string RawToken = "raw-refresh-token";

        private readonly IAuthDbContext _db = Substitute.For<IAuthDbContext>();
        private readonly IJwtTokenService _jwt = Substitute.For<IJwtTokenService>();
        private readonly ITenantContext _tenantContext = Substitute.For<ITenantContext>();
        private readonly User _user = User.CreateActive("John Doe", "john.doe", "john@contoso.com", "hash");
        private readonly Tenant _tenant = SessionTestData.CreateTenant("contoso");
        private readonly RefreshToken _token;

        public RefreshTokenCommandHandlerTests()
        {
            _token = new RefreshToken { Token = RawToken, UserId = _user.Id, User = _user, ExpiresAt = DateTime.UtcNow.AddDays(1) };
            var refreshTokens = MockDbSetHelper.CreateMockDbSet(new List<RefreshToken> { _token });
            var memberships = MockDbSetHelper.CreateMockDbSet(new List<TenantMembership> { SessionTestData.CreateMembership(_tenant, _user) });
            _db.RefreshTokens.Returns(refreshTokens);
            _db.TenantMemberships.Returns(memberships);
            _tenantContext.ResolvedTenantId.Returns(_tenant.Id);
            _jwt.GenerateRefreshToken().Returns(("new-refresh-token", DateTime.UtcNow.AddDays(7)));
        }

        [Fact]
        public async Task Should_ThrowUnauthorizedAndNotRotateTheToken_When_UserIsInactive()
        {
            _user.IsActive = false;

            var act = () => Handle();

            (await act.Should().ThrowAsync<UnauthorizedAccessException>())
                .Which.Message.Should().Be("Invalid or expired refresh token.");
            _token.IsRevoked.Should().BeFalse();
            _db.RefreshTokens.DidNotReceive().Add(Arg.Any<RefreshToken>());
        }

        private Task<LoginResponse> Handle(string token = RawToken) =>
            new RefreshTokenCommandHandler(_db, _jwt, _tenantContext, NullLogger<RefreshTokenCommandHandler>.Instance)
                .Handle(new RefreshTokenCommand(token), TestContext.Current.CancellationToken);
    }
}
