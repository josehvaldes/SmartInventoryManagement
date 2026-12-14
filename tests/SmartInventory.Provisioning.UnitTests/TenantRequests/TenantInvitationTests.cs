using FluentAssertions;
using SmartInventory.Domain.Exceptions;
using SmartInventory.Domain.Identity;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.TenantRequests
{
    public class TenantInvitationTests
    {
        private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        private static readonly TimeSpan SevenDays = TimeSpan.FromDays(7);
        private const string CodeHash = "ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789";

        [Fact]
        public void Should_SetExpirationFromTimeToLive_When_Created()
        {
            var requestId = Guid.NewGuid();

            var invitation = TenantInvitation.Create(requestId, CodeHash, Now, SevenDays);

            invitation.Id.Should().NotBeEmpty();
            invitation.TenantRequestId.Should().Be(requestId);
            invitation.InvitationCodeHash.Should().Be(CodeHash);
            invitation.CreatedAt.Should().Be(Now);
            invitation.ExpiresAt.Should().Be(Now.AddDays(7));
            invitation.IsAccepted.Should().BeFalse();
            invitation.IsRevoked.Should().BeFalse();
        }

        [Fact]
        public void Should_Throw_When_CreatedWithoutTenantRequestId()
        {
            var act = () => TenantInvitation.Create(Guid.Empty, CodeHash, Now, SevenDays);

            act.Should().Throw<ArgumentException>();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Should_Throw_When_CreatedWithoutCodeHash(string? codeHash)
        {
            var act = () => TenantInvitation.Create(Guid.NewGuid(), codeHash!, Now, SevenDays);

            act.Should().Throw<ArgumentException>();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void Should_Throw_When_CreatedWithNonPositiveTimeToLive(int days)
        {
            var act = () => TenantInvitation.Create(Guid.NewGuid(), CodeHash, Now, TimeSpan.FromDays(days));

            act.Should().Throw<ArgumentOutOfRangeException>();
        }

        [Fact]
        public void Should_NotBeExpired_When_BeforeExpiresAt()
        {
            var invitation = TenantInvitation.Create(Guid.NewGuid(), CodeHash, Now, SevenDays);

            invitation.IsExpired(Now.AddDays(7).AddTicks(-1)).Should().BeFalse();
        }

        [Fact]
        public void Should_BeExpired_When_AtOrAfterExpiresAt()
        {
            var invitation = TenantInvitation.Create(Guid.NewGuid(), CodeHash, Now, SevenDays);

            invitation.IsExpired(Now.AddDays(7)).Should().BeTrue();
            invitation.IsExpired(Now.AddDays(8)).Should().BeTrue();
        }

        [Fact]
        public void Should_SetAcceptedAt_When_AcceptedBeforeExpiration()
        {
            var invitation = TenantInvitation.Create(Guid.NewGuid(), CodeHash, Now, SevenDays);

            invitation.Accept(Now.AddDays(1));

            invitation.IsAccepted.Should().BeTrue();
            invitation.AcceptedAt.Should().Be(Now.AddDays(1));
        }

        [Fact]
        public void Should_KeepFirstAcceptedAt_When_AcceptedTwice()
        {
            var invitation = TenantInvitation.Create(Guid.NewGuid(), CodeHash, Now, SevenDays);
            invitation.Accept(Now.AddDays(1));

            // Even after the expiration date: an accepted invitation stays accepted.
            invitation.Accept(Now.AddDays(10));

            invitation.AcceptedAt.Should().Be(Now.AddDays(1));
        }

        [Fact]
        public void Should_Throw_When_AcceptedAfterExpiration()
        {
            var invitation = TenantInvitation.Create(Guid.NewGuid(), CodeHash, Now, SevenDays);

            var act = () => invitation.Accept(Now.AddDays(7));

            act.Should().Throw<InvalidInvitationStateException>()
                .Which.EntityId.Should().Be(invitation.Id);
            invitation.IsAccepted.Should().BeFalse();
        }

        [Fact]
        public void Should_Throw_When_AcceptingRevokedInvitation()
        {
            var invitation = TenantInvitation.Create(Guid.NewGuid(), CodeHash, Now, SevenDays);
            invitation.MarkAsRevoked(Now);

            var act = () => invitation.Accept(Now.AddDays(1));

            act.Should().Throw<InvalidInvitationStateException>()
                .Which.EntityId.Should().Be(invitation.Id);
            invitation.IsAccepted.Should().BeFalse();
        }
    }
}
