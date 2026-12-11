using FluentAssertions;
using NSubstitute;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Exceptions;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Cache;
using SmartInventory.Provisioning.Application.Common.Exceptions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.UpdateTenantRequestStatus;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.TenantRequests
{
    public class UpdateTenantRequestStatusCommandHandlerTests
    {
        private readonly IAuthDbContext _db = Substitute.For<IAuthDbContext>();
        private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
        private readonly ICacheKeyFactory _cacheKeyFactory = Substitute.For<ICacheKeyFactory>();
        private readonly ICacheService _cache = Substitute.For<ICacheService>();
        private readonly TenantRequest _request =
            TenantRequest.Create("Test Tenant", "test-tenant", "John Doe", "john@test.com", "1234567890");

        public UpdateTenantRequestStatusCommandHandlerTests()
        {
            var dbSet = MockDbSetHelper.CreateMockDbSet(new List<TenantRequest> { _request });
            _db.TenantRequests.Returns(dbSet);
            _currentUser.UserId.Returns("admin-oid");
            _currentUser.UserName.Returns("admin@contoso.com");
            _cacheKeyFactory.ById<TenantRequestDto>(_request.Id).Returns("tenantrequest-key");
        }

        [Fact]
        public async Task Should_AcceptWithCurrentUserAsDecider_When_StatusIsInvited()
        {
            var result = await Handle(new UpdateTenantRequestStatusCommand(_request.Id, TenantRequestStatus.Invited, null));

            result.Status.Should().Be("Invited");
            result.DecidedById.Should().Be("admin-oid");
            result.DecidedBy.Should().Be("admin@contoso.com");
            // The invitation is created later by the invitation job (Feature 0002).
            _request.Invitation.Should().BeNull();
            await _cache.Received(1).RemoveAsync("tenantrequest-key");
        }

        [Fact]
        public async Task Should_RejectWithReason_When_StatusIsRejected()
        {
            var result = await Handle(new UpdateTenantRequestStatusCommand(_request.Id, TenantRequestStatus.Rejected, "Duplicate company"));

            result.Status.Should().Be("Rejected");
            result.DecisionReason.Should().Be("Duplicate company");
        }

        [Fact]
        public async Task Should_UseUserIdAsName_When_UserNameIsMissing()
        {
            _currentUser.UserName.Returns((string?)null);

            var result = await Handle(new UpdateTenantRequestStatusCommand(_request.Id, TenantRequestStatus.Invited, null));

            result.DecidedBy.Should().Be("admin-oid");
        }

        [Fact]
        public async Task Should_ThrowNotFound_When_RequestDoesNotExist()
        {
            var act = () => Handle(new UpdateTenantRequestStatusCommand(Guid.NewGuid(), TenantRequestStatus.Invited, null));

            await act.Should().ThrowAsync<EntityNotFoundException>();
        }

        [Fact]
        public async Task Should_ThrowUnauthorized_When_UserHasNoObjectId()
        {
            _currentUser.UserId.Returns((string?)null);

            var act = () => Handle(new UpdateTenantRequestStatusCommand(_request.Id, TenantRequestStatus.Invited, null));

            await act.Should().ThrowAsync<UnauthorizedAccessException>();
            _request.Status.Should().Be(TenantRequestStatus.Requested);
        }

        [Fact]
        public async Task Should_ThrowInvalidTransition_When_RequestWasAlreadyDecided()
        {
            await Handle(new UpdateTenantRequestStatusCommand(_request.Id, TenantRequestStatus.Invited, null));

            var act = () => Handle(new UpdateTenantRequestStatusCommand(_request.Id, TenantRequestStatus.Rejected, "Too late"));

            await act.Should().ThrowAsync<InvalidStatusTransitionException>();
        }

        private Task<TenantRequestDto> Handle(UpdateTenantRequestStatusCommand command) =>
            new UpdateTenantRequestStatusCommandHandler(_db, _currentUser, _cacheKeyFactory, _cache)
                .Handle(command, TestContext.Current.CancellationToken);
    }
}
