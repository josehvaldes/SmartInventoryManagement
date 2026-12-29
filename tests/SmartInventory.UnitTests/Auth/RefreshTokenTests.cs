using FluentAssertions;
using SmartInventory.Domain.Identity;
using Xunit;

namespace SmartInventory.UnitTests.Auth
{
    public class RefreshTokenTests
    {
        private static readonly DateTime ExpiresAt = new(2027, 1, 10, 12, 0, 0, DateTimeKind.Utc);
        private readonly RefreshToken _token = RefreshToken.Issue("first-hash", Guid.NewGuid(), Guid.NewGuid(), ExpiresAt.AddDays(-1));

        [Fact]
        public void Should_RevokeItAndKeepUserTenantAndFamily_When_AnActiveTokenIsRotated()
        {
            var replacement = _token.Rotate("second-hash", ExpiresAt);

            _token.IsRevoked.Should().BeTrue();
            _token.ReplacedByTokenHash.Should().Be("second-hash");

            replacement.Id.Should().NotBe(_token.Id);
            replacement.TokenHash.Should().Be("second-hash");
            replacement.ExpiresAt.Should().Be(ExpiresAt);
            replacement.IsRevoked.Should().BeFalse();
            replacement.ReplacedByTokenHash.Should().BeNull();
            replacement.UserId.Should().Be(_token.UserId);
            replacement.TenantId.Should().Be(_token.TenantId);
            replacement.FamilyId.Should().Be(_token.FamilyId);
        }

        [Fact]
        public void Should_ThrowAndNotReplaceIt_When_ARevokedTokenIsRotated()
        {
            _token.Revoke();

            var act = () => _token.Rotate("second-hash", ExpiresAt);

            act.Should().Throw<InvalidOperationException>().Which.Message.Should().NotContain("hash");
            _token.ReplacedByTokenHash.Should().BeNull();
        }

        [Fact]
        public void Should_StayRevoked_When_RevokedTwice()
        {
            _token.Revoke();
            _token.Revoke();

            _token.IsRevoked.Should().BeTrue();
        }
    }
}
