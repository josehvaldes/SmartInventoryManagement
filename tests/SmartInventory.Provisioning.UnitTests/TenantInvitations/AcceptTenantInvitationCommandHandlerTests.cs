using FluentAssertions;
using NSubstitute;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Cache;
using SmartInventory.Provisioning.Application.Common.Exceptions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Security;
using SmartInventory.Provisioning.Application.Features.TenantInvitations.Commands.AcceptTenantInvitation;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;
using SmartInventory.Provisioning.UnitTests.TenantRequests;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.TenantInvitations
{
    public class AcceptTenantInvitationCommandHandlerTests
    {
        private const string Code = "valid-invitation-code";
        private static readonly DateTime CreatedAt = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

        private readonly IAuthDbContext _db = Substitute.For<IAuthDbContext>();
        private readonly ICacheKeyFactory _cacheKeyFactory = Substitute.For<ICacheKeyFactory>();
        private readonly ICacheService _cache = Substitute.For<ICacheService>();
        private readonly TimeProvider _timeProvider = Substitute.For<TimeProvider>();
        private readonly TenantRequest _request = CreateRequestWithInvitation(Code);

        public AcceptTenantInvitationCommandHandlerTests()
        {
            // Another request's invitation, to check the lookup matches on the hash.
            var other = CreateRequestWithInvitation("another-code");
            // Assign the mock DbSet to a variable before Returns (NSubstitute pitfall).
            var requests = MockDbSetHelper.CreateMockDbSet(new List<TenantRequest> { other, _request });
            _db.TenantRequests.Returns(requests);
            SetUsers();
            _cacheKeyFactory.ById<TenantRequestDto>(_request.Id).Returns("tenantrequest-key");
            SetNow(CreatedAt.AddDays(1));
        }

        [Fact]
        public async Task Should_AcceptAndReturnRequestId_When_CodeIsValid()
        {
            var result = await Handle(Code);

            result.Result.Should().Be(InvitationAcceptanceResult.Accepted);
            result.TenantRequestId.Should().Be(_request.Id);
            result.Status.Should().Be("Provisioning");
            _request.Status.Should().Be(TenantRequestStatus.Provisioning);
            await _cache.Received(1).RemoveAsync("tenantrequest-key");
        }

        [Fact]
        public async Task Should_ReturnAlreadyAccepted_When_AcceptedTwice()
        {
            await Handle(Code);

            var result = await Handle(Code);

            result.Result.Should().Be(InvitationAcceptanceResult.AlreadyAccepted);
            result.TenantRequestId.Should().Be(_request.Id);
            result.Status.Should().Be("Provisioning");
        }

        [Fact]
        public async Task Should_ReturnExpiredWithoutThrowing_When_InvitationExpired()
        {
            SetNow(CreatedAt.AddDays(7));

            var result = await Handle(Code);

            // Returned, not thrown: the UnitOfWork behavior then saves the Expired status.
            result.Result.Should().Be(InvitationAcceptanceResult.Expired);
            result.Status.Should().Be("Expired");
            _request.Status.Should().Be(TenantRequestStatus.Expired);
            await _cache.Received(1).RemoveAsync("tenantrequest-key");
        }

        [Fact]
        public async Task Should_ReturnRevokedWithoutThrowing_When_InvitationIsRevoked()
        {
            _request.Invitation!.MarkAsRevoked(CreatedAt);

            var result = await Handle(Code);

            result.Result.Should().Be(InvitationAcceptanceResult.Revoked);
            result.Status.Should().Be("Invited");
            _request.Status.Should().Be(TenantRequestStatus.Invited);
        }

        [Fact]
        public async Task Should_ThrowNotFoundWithoutCode_When_CodeIsUnknown()
        {
            var act = () => Handle("unknown-code");

            (await act.Should().ThrowAsync<EntityNotFoundException>())
                .Which.Message.Should().NotContain("unknown-code");
            _request.Status.Should().Be(TenantRequestStatus.Invited);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Should_ReturnOwnerHasAccount_When_AUserHasTheOwnerEmail(bool isActive)
        {
            var owner = User.CreateActive("John Existing", "john.existing", "john@contoso.com", "hash");
            owner.IsActive = isActive;
            SetUsers(owner);

            var result = await Handle(Code);

            result.OwnerHasAccount.Should().BeTrue();
        }

        [Fact]
        public async Task Should_ReturnOwnerHasNoAccount_When_NoUserHasTheOwnerEmail()
        {
            SetUsers(User.CreateActive("Jane Other", "jane.other", "jane@other.com", "hash"));

            var result = await Handle(Code);

            result.OwnerHasAccount.Should().BeFalse();
        }

        private Task<Application.Features.TenantInvitations.DTO.AcceptTenantInvitationResultDto> Handle(string code) =>
            new AcceptTenantInvitationCommandHandler(_db, _cacheKeyFactory, _cache, _timeProvider)
                .Handle(new AcceptTenantInvitationCommand(code), TestContext.Current.CancellationToken);

        private void SetUsers(params User[] users)
        {
            var dbSet = MockDbSetHelper.CreateMockDbSet(users.ToList());
            _db.Users.Returns(dbSet);
        }

        private void SetNow(DateTime utcNow) => _timeProvider.GetUtcNow().Returns(new DateTimeOffset(utcNow));

        private static TenantRequest CreateRequestWithInvitation(string code)
        {
            var request = TenantRequest.Create("Contoso", "contoso", "John Doe", "john@contoso.com", "1234567890");
            request.UpdateStatus(TenantRequestStatus.Invited, new TenantRequestDecider("admin-oid", "admin@contoso.com"));
            request.CreateInvitation(Hash.ComputeSha256Hash(code), CreatedAt, TimeSpan.FromDays(7));
            return request;
        }
    }
}
