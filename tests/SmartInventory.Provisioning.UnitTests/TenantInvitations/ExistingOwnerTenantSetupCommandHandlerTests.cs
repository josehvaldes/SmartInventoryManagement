using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using NSubstitute;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Cache;
using SmartInventory.Provisioning.Application.Common.Exceptions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Security;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;
using SmartInventory.Provisioning.Application.Features.TenantSetup;
using SmartInventory.Provisioning.Application.Features.TenantSetup.Commands;
using SmartInventory.Provisioning.Application.Features.TenantSetup.DTO;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.TenantInvitations
{
    public class ExistingOwnerTenantSetupCommandHandlerTests
    {
        private const string Code = "valid-invitation-code";
        private const string Password = "current-password";
        private const string OwnerEmail = "john@contoso.com";
        private static readonly DateTime AcceptedAt = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

        private readonly IAuthDbContext _db = Substitute.For<IAuthDbContext>();
        private readonly ICacheKeyFactory _cacheKeyFactory = Substitute.For<ICacheKeyFactory>();
        private readonly ICacheService _cache = Substitute.For<ICacheService>();
        private readonly TenantRequest _request = CreateProvisioningRequest();
        private readonly User _owner;
        private readonly string _passwordHash;

        // The real hasher, so the tests prove that the password itself is checked.
        private IPasswordHasher<User> _hasher = new PasswordHasher<User>();

        public ExistingOwnerTenantSetupCommandHandlerTests()
        {
            _passwordHash = _hasher.HashPassword(null!, Password);
            _owner = User.CreateActive("John Existing", "john.existing", OwnerEmail, _passwordHash);
            // Another account, to check that the owner is found by the email of the request.
            var other = User.CreateActive("Jane Other", "jane.other", "jane@other.com", _hasher.HashPassword(null!, "other-password"));

            var requests = MockDbSetHelper.CreateMockDbSet(new List<TenantRequest> { _request });
            var tenants = MockDbSetHelper.CreateMockDbSet(new List<Tenant>());
            var users = MockDbSetHelper.CreateMockDbSet(new List<User> { other, _owner });
            var memberships = MockDbSetHelper.CreateMockDbSet(new List<TenantMembership>());

            _db.TenantRequests.Returns(requests);
            _db.Tenants.Returns(tenants);
            _db.Users.Returns(users);
            _db.TenantMemberships.Returns(memberships);
            _cacheKeyFactory.ById<TenantRequestDto>(_request.Id).Returns("request-key");
        }

        [Fact]
        public async Task Should_CreateTenantAndAdminMembershipForTheExistingUser_When_PasswordIsCorrect()
        {
            var result = await Handle();

            result.UserId.Should().Be(_owner.Id);
            result.TenantName.Should().Be("Contoso");
            result.TenantSlug.Should().Be("contoso");
            result.TenantUsername.Should().Be("john.existing");
            result.TenantOwnerEmail.Should().Be(OwnerEmail);
            result.Role.Should().Be(TenantRole.Admin);
            result.TenantStatus.Should().Be(TenantStatus.Active);
            result.TenantRequestStatus.Should().Be(TenantRequestStatus.Completed);

            _db.Tenants.Received(1).Add(Arg.Is<Tenant>(tenant =>
                tenant.Id == result.TenantId && tenant.Slug == "contoso" && tenant.Status == TenantStatus.Active));
            _db.TenantMemberships.Received(1).Add(Arg.Is<TenantMembership>(membership =>
                membership.TenantId == result.TenantId &&
                membership.UserId == _owner.Id &&
                membership.Role == TenantRole.Admin &&
                membership.IsActive));
            _db.Users.DidNotReceive().Add(Arg.Any<User>());

            _request.Status.Should().Be(TenantRequestStatus.Completed);
            _request.TenantId.Should().Be(result.TenantId);
            await _cache.Received(1).RemoveAsync("request-key");
        }

        [Fact]
        public async Task Should_NotChangeTheUser_When_PasswordIsCorrect()
        {
            await Handle();

            AssertOwnerUnchanged();
        }

        [Fact]
        public async Task Should_SucceedAndKeepTheHash_When_TheHashNeedsRehashing()
        {
            _hasher = Substitute.For<IPasswordHasher<User>>();
            _hasher.VerifyHashedPassword(_owner, _passwordHash, Password).Returns(PasswordVerificationResult.SuccessRehashNeeded);

            var result = await Handle();

            result.UserId.Should().Be(_owner.Id);
            AssertOwnerUnchanged();
            _hasher.DidNotReceive().HashPassword(Arg.Any<User>(), Arg.Any<string>());
        }

        [Fact]
        public async Task Should_ThrowUnauthorized_When_PasswordIsWrong()
        {
            var act = () => Handle(password: "wrong-password");

            (await act.Should().ThrowAsync<UnauthorizedAccessException>())
                .Which.Message.Should().NotContain("wrong-password");
            AssertNothingAdded();
        }

        [Fact]
        public async Task Should_ThrowTheSameErrorAsAWrongPassword_When_UserIsInactive()
        {
            var wrongPassword = () => Handle(password: "wrong-password");
            var expected = (await wrongPassword.Should().ThrowAsync<UnauthorizedAccessException>()).Which.Message;
            _owner.IsActive = false;

            var act = () => Handle();

            (await act.Should().ThrowAsync<UnauthorizedAccessException>()).Which.Message.Should().Be(expected);
            _owner.IsActive.Should().BeFalse();
            AssertNothingAdded();
        }

        [Fact]
        public async Task Should_ThrowConflictForEmail_When_NoUserHasTheOwnerEmail()
        {
            var users = MockDbSetHelper.CreateMockDbSet(new List<User>());
            _db.Users.Returns(users);

            var act = () => Handle();

            (await act.Should().ThrowAsync<TenantSetupConflictException>()).Which.Property.Should().Be("email");
            AssertNothingAdded();
        }

        [Fact]
        public async Task Should_ThrowNotFoundWithoutCode_When_CodeIsUnknown()
        {
            var act = () => Handle(code: "unknown-code");

            (await act.Should().ThrowAsync<EntityNotFoundException>())
                .Which.Message.Should().NotContain("unknown-code");
            AssertNothingAdded();
        }

        [Fact]
        public async Task Should_ThrowConflictForStatus_When_RequestIsAlreadyCompleted()
        {
            _request.Complete(Guid.NewGuid());

            var act = () => Handle();

            (await act.Should().ThrowAsync<TenantSetupConflictException>()).Which.Property.Should().Be("status");
            AssertNothingAdded();
        }

        [Fact]
        public async Task Should_ThrowConflictForSlug_When_TenantSlugAlreadyExists()
        {
            var tenants = MockDbSetHelper.CreateMockDbSet(new List<Tenant> { Tenant.Create("Existing Contoso", "contoso") });
            _db.Tenants.Returns(tenants);

            var act = () => Handle();

            (await act.Should().ThrowAsync<TenantSetupConflictException>()).Which.Property.Should().Be("slug");
            _request.Status.Should().Be(TenantRequestStatus.Provisioning);
            AssertNothingAdded();
        }

        private Task<TenantSetupDto> Handle(string code = Code, string password = Password) =>
            new ExistingOwnerTenantSetupCommandHandler(_db, _hasher, new TenantSetupService(_db, _cacheKeyFactory, _cache))
                .Handle(new ExistingOwnerTenantSetupCommand(code, password), TestContext.Current.CancellationToken);

        private void AssertOwnerUnchanged()
        {
            _owner.PasswordHash.Should().Be(_passwordHash);
            _owner.Name.Should().Be("John Existing");
            _owner.Username.Should().Be("john.existing");
            _owner.Email.Should().Be(OwnerEmail);
            _owner.IsActive.Should().BeTrue();
        }

        private void AssertNothingAdded()
        {
            _db.Tenants.DidNotReceive().Add(Arg.Any<Tenant>());
            _db.Users.DidNotReceive().Add(Arg.Any<User>());
            _db.TenantMemberships.DidNotReceive().Add(Arg.Any<TenantMembership>());
        }

        private static TenantRequest CreateProvisioningRequest()
        {
            var request = TenantRequest.Create("Contoso", "contoso", "John Doe", OwnerEmail, "1234567890");
            request.UpdateStatus(TenantRequestStatus.Invited, new TenantRequestDecider("admin-oid", "admin@contoso.com"));
            request.CreateInvitation(Hash.ComputeSha256Hash(Code), AcceptedAt, TimeSpan.FromDays(7));
            request.AcceptInvitation(AcceptedAt);
            return request;
        }
    }
}
