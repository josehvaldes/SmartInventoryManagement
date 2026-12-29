using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartInventory.Application.Common.Behaviors;
using SmartInventory.Application.Common.Exceptions;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Tenants;
using SmartInventory.Application.Features.Auth.Commands;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Identity.Abstractions.Security;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.UnitTests.Auth
{
    public class RefreshTokenCommandHandlerTests
    {
        private const string RawToken = "raw-refresh-token";
        private const string NewRawToken = "new-refresh-token";
        private const string InvalidTokenMessage = "Invalid or expired refresh token.";
        private static readonly DateTime NewExpiry = DateTime.UtcNow.AddDays(7);

        private readonly IAuthDbContext _db = Substitute.For<IAuthDbContext>();
        private readonly IJwtTokenService _jwt = Substitute.For<IJwtTokenService>();
        private readonly ITenantContext _tenantContext = Substitute.For<ITenantContext>();
        private readonly User _user = User.CreateActive("John Doe", "john.doe", "john@contoso.com", "hash");
        private readonly Tenant _tenant = SessionTestData.CreateTenant("contoso");
        private readonly Tenant _otherTenant = SessionTestData.CreateTenant("fabrikam");
        private readonly RefreshToken _token;

        // The user is a member of both tenants and the token belongs to the first one.
        public RefreshTokenCommandHandlerTests()
        {
            _token = SessionTestData.CreateRefreshToken(RawToken, _user, _tenant);
            SetTokens(_token);
            SetMemberships(
                SessionTestData.CreateMembership(_otherTenant, _user, TenantRole.Admin),
                SessionTestData.CreateMembership(_tenant, _user, TenantRole.Member));
            _tenantContext.ResolvedTenantId.Returns(_tenant.Id);
            _jwt.GenerateRefreshToken().Returns((NewRawToken, NewExpiry));
            _jwt.AccessTokenExpirySeconds.Returns(900);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Should_RotateTheTokenForItsTenant_When_TheSlugMatchesOrIsNotSent(bool slugSent)
        {
            _tenantContext.ResolvedTenantId.Returns(slugSent ? _tenant.Id : Guid.Empty);
            _jwt.GenerateAccessToken(_user, Arg.Is<TenantMembership>(membership =>
                membership.TenantId == _tenant.Id && membership.Role == TenantRole.Member)).Returns("access-token");

            var result = await Handle();

            result.Outcome.Should().Be(RefreshTokenOutcome.Refreshed);
            result.Session!.AccessToken.Should().Be("access-token");
            result.Session.Username.Should().Be("john.doe");
            result.Session.RawRefreshToken.Should().Be(NewRawToken);
            result.Session.RefreshTokenExpiry.Should().Be(NewExpiry);

            var newHash = Hash.ComputeSha256Hash(NewRawToken);
            _token.IsRevoked.Should().BeTrue();
            _token.ReplacedByTokenHash.Should().Be(newHash);
            _db.RefreshTokens.Received(1).Add(Arg.Is<RefreshToken>(token =>
                token.TokenHash == newHash && token.TenantId == _tenant.Id && token.FamilyId == _token.FamilyId && !token.IsRevoked));
        }

        [Fact]
        public async Task Should_ThrowMismatchAndNotRotate_When_TheSlugIsOfAnotherTenantOfTheUser()
        {
            _tenantContext.ResolvedTenantId.Returns(_otherTenant.Id);

            var act = () => Handle();

            var exception = (await act.Should().ThrowAsync<TenantException>()).Which;
            exception.StatusCode.Should().Be(403);
            exception.ErrorCode.Should().Be(TenantErrorCodes.Mismatch);
            AssertNotRotated();
        }

        [Fact]
        public async Task Should_ReturnReuseDetectedAndRevokeTheActiveToken_When_ARotatedTokenIsReused()
        {
            var active = _token.Rotate("active-hash", NewExpiry);
            SetTokens(_token, active);

            var result = await Handle();

            result.Outcome.Should().Be(RefreshTokenOutcome.ReuseDetected);
            result.Session.Should().BeNull();
            active.IsRevoked.Should().BeTrue();
            AssertNoTokenIssued();
        }

        // UnitOfWorkBehavior does not save when the handler throws, so throwing here would lose the revocation.
        [Fact]
        public async Task Should_SaveTheRevocation_When_ReuseIsDetected()
        {
            SetTokens(_token, _token.Rotate("active-hash", NewExpiry));
            var unitOfWork = Substitute.For<IAuthUnitOfWork>();

            await new UnitOfWorkBehavior<RefreshTokenCommand, RefreshTokenResult>([], [unitOfWork])
                .Handle(new RefreshTokenCommand(RawToken), _ => Handle(), TestContext.Current.CancellationToken);

            await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Should_KeepTheOtherSessions_When_ReuseIsDetected()
        {
            var active = _token.Rotate("active-hash", NewExpiry);
            var otherSession = SessionTestData.CreateRefreshToken("other-session-token", _user, _tenant);
            SetTokens(_token, active, otherSession);

            await Handle();

            active.IsRevoked.Should().BeTrue();
            otherSession.IsRevoked.Should().BeFalse();
        }

        [Fact]
        public async Task Should_DetectTheReuse_When_TheRevokedTokenHasAlsoExpired()
        {
            var expired = SessionTestData.CreateRefreshToken(RawToken, _user, _tenant, DateTime.UtcNow.AddMinutes(-1));
            var active = expired.Rotate("active-hash", NewExpiry);
            SetTokens(expired, active);

            var result = await Handle();

            result.Outcome.Should().Be(RefreshTokenOutcome.ReuseDetected);
            active.IsRevoked.Should().BeTrue();
        }

        [Fact]
        public async Task Should_DetectTheReuse_When_TheSlugIsOfAnotherTenant()
        {
            var active = _token.Rotate("active-hash", NewExpiry);
            SetTokens(_token, active);
            _tenantContext.ResolvedTenantId.Returns(_otherTenant.Id);

            var result = await Handle();

            result.Outcome.Should().Be(RefreshTokenOutcome.ReuseDetected);
            active.IsRevoked.Should().BeTrue();
        }

        [Fact]
        public async Task Should_ThrowUnauthorizedAndChangeNothing_When_TokenIsUnknown()
        {
            var act = () => Handle("unknown-token");

            (await act.Should().ThrowAsync<UnauthorizedAccessException>()).Which.Message.Should().Be(InvalidTokenMessage);
            AssertNotRotated();
        }

        [Fact]
        public async Task Should_ThrowUnauthorizedAndNotRotate_When_TokenHasExpired()
        {
            var expired = SessionTestData.CreateRefreshToken(RawToken, _user, _tenant, DateTime.UtcNow.AddMinutes(-1));
            SetTokens(expired);

            var act = () => Handle();

            (await act.Should().ThrowAsync<UnauthorizedAccessException>()).Which.Message.Should().Be(InvalidTokenMessage);
            expired.IsRevoked.Should().BeFalse();
            AssertNoTokenIssued();
        }

        [Fact]
        public async Task Should_ThrowUnauthorizedAndNotRotateTheToken_When_UserIsInactive()
        {
            _user.IsActive = false;

            var act = () => Handle();

            (await act.Should().ThrowAsync<UnauthorizedAccessException>()).Which.Message.Should().Be(InvalidTokenMessage);
            AssertNotRotated();
        }

        [Theory]
        [InlineData("none")]
        [InlineData("inactive")]
        [InlineData("suspended tenant")]
        public async Task Should_ThrowAccessDeniedAndNotRotate_When_UserHasNoActiveMembershipInTheTenantOfTheToken(string scenario)
        {
            // The membership in the other tenant stays active, and must not be enough.
            var other = SessionTestData.CreateMembership(_otherTenant, _user, TenantRole.Admin);
            switch (scenario)
            {
                case "none":
                    SetMemberships(other);
                    break;
                case "inactive":
                    SetMemberships(other, SessionTestData.CreateMembership(_tenant, _user, isActive: false));
                    break;
                case "suspended tenant":
                    _tenant.UpdateStatus(TenantStatus.Suspended);
                    break;
            }

            var act = () => Handle();

            var exception = (await act.Should().ThrowAsync<TenantException>()).Which;
            exception.StatusCode.Should().Be(403);
            exception.ErrorCode.Should().Be(TenantErrorCodes.AccessDenied);
            AssertNotRotated();
        }

        private Task<RefreshTokenResult> Handle(string token = RawToken) =>
            new RefreshTokenCommandHandler(_db, _jwt, _tenantContext, NullLogger<RefreshTokenCommandHandler>.Instance)
                .Handle(new RefreshTokenCommand(token), TestContext.Current.CancellationToken);

        private void SetTokens(params RefreshToken[] tokens)
        {
            var set = MockDbSetHelper.CreateMockDbSet(tokens.ToList());
            _db.RefreshTokens.Returns(set);
        }

        private void SetMemberships(params TenantMembership[] memberships)
        {
            var set = MockDbSetHelper.CreateMockDbSet(memberships.ToList());
            _db.TenantMemberships.Returns(set);
        }

        private void AssertNotRotated()
        {
            _token.IsRevoked.Should().BeFalse();
            _token.ReplacedByTokenHash.Should().BeNull();
            AssertNoTokenIssued();
        }

        private void AssertNoTokenIssued()
        {
            _db.RefreshTokens.DidNotReceive().Add(Arg.Any<RefreshToken>());
            _jwt.DidNotReceive().GenerateAccessToken(Arg.Any<User>(), Arg.Any<TenantMembership>());
        }
    }
}
