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
        // Another session of the same user, so another family.
        private readonly RefreshToken _otherToken;

        public RevokeTokenCommandHandlerTests()
        {
            var user = User.CreateActive("John Doe", "john.doe", "john@contoso.com", "hash");
            var tenant = SessionTestData.CreateTenant("contoso");
            _token = SessionTestData.CreateRefreshToken(RawToken, user, tenant);
            _otherToken = SessionTestData.CreateRefreshToken("other-token", user, tenant);
            SetTokens(_otherToken, _token);
        }

        [Fact]
        public async Task Should_RevokeOnlyThatSession_When_TheRawValueOfAnActiveTokenIsSent()
        {
            await Handle(RawToken);

            _token.IsRevoked.Should().BeTrue();
            _otherToken.IsRevoked.Should().BeFalse();
        }

        [Fact]
        public async Task Should_RevokeTheActiveTokenOfTheFamily_When_ARotatedTokenIsSent()
        {
            var active = _token.Rotate("active-hash", DateTime.UtcNow.AddDays(7));
            SetTokens(_otherToken, _token, active);

            await Handle(RawToken);

            active.IsRevoked.Should().BeTrue();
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
        public async Task Should_FinishWithoutError_When_TheWholeFamilyIsAlreadyRevoked()
        {
            _token.Revoke();

            await Handle(RawToken);

            _token.IsRevoked.Should().BeTrue();
            _otherToken.IsRevoked.Should().BeFalse();
        }

        private void SetTokens(params RefreshToken[] tokens)
        {
            var set = MockDbSetHelper.CreateMockDbSet(tokens.ToList());
            _db.RefreshTokens.Returns(set);
        }

        private Task Handle(string token) =>
            new RevokeTokenCommandHandler(_db, NullLogger<RevokeTokenCommandHandler>.Instance)
                .Handle(new RevokeTokenCommand(token), TestContext.Current.CancellationToken);
    }
}
