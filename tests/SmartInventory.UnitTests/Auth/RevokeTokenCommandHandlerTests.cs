using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartInventory.Application.Features.Auth.Commands;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.UnitTests.Auth
{
    public class RevokeTokenCommandHandlerTests
    {
        private const string RawToken = "raw-refresh-token";

        private readonly IAuthDbContext _db = Substitute.For<IAuthDbContext>();
        private readonly RefreshToken _token;
        private readonly RefreshToken _otherToken;

        public RevokeTokenCommandHandlerTests()
        {
            var user = User.CreateActive("John Doe", "john.doe", "john@contoso.com", "hash");
            var tenant = SessionTestData.CreateTenant("contoso");
            _token = SessionTestData.CreateRefreshToken(RawToken, user, tenant);
            _otherToken = SessionTestData.CreateRefreshToken("other-token", user, tenant);
            var refreshTokens = MockDbSetHelper.CreateMockDbSet(new List<RefreshToken> { _otherToken, _token });
            _db.RefreshTokens.Returns(refreshTokens);
        }

        [Fact]
        public async Task Should_RevokeOnlyThatToken_When_TheRawValueOfAnActiveTokenIsSent()
        {
            await Handle(RawToken);

            _token.IsRevoked.Should().BeTrue();
            _otherToken.IsRevoked.Should().BeFalse();
        }

        [Fact]
        public async Task Should_ChangeNothing_When_TokenIsUnknown()
        {
            await Handle("unknown-token");

            _token.IsRevoked.Should().BeFalse();
            _otherToken.IsRevoked.Should().BeFalse();
        }

        [Fact]
        public async Task Should_ChangeNothing_When_TheStoredHashIsSentInsteadOfTheRawValue()
        {
            await Handle(_token.TokenHash);

            _token.IsRevoked.Should().BeFalse();
        }

        [Fact]
        public async Task Should_FinishWithoutError_When_TokenIsAlreadyRevoked()
        {
            _token.Revoke();

            await Handle(RawToken);

            _token.IsRevoked.Should().BeTrue();
            _otherToken.IsRevoked.Should().BeFalse();
        }

        private Task Handle(string token) =>
            new RevokeTokenCommandHandler(_db, NullLogger<RevokeTokenCommandHandler>.Instance)
                .Handle(new RevokeTokenCommand(token), TestContext.Current.CancellationToken);
    }
}
