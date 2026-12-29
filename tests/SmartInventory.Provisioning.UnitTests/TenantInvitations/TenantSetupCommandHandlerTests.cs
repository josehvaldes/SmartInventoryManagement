using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using NSubstitute;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Exceptions;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Cache;
using SmartInventory.Provisioning.Application.Common.Exceptions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Security;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;
using SmartInventory.Provisioning.Application.Features.TenantSetup;
using SmartInventory.Provisioning.Application.Features.TenantSetup.Commands;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.TenantInvitations
{
    public class TenantSetupCommandHandlerTests
    {
        private const string Code = "valid-invitation-code";
        private const string Password = "StrongPassword123";
        private static readonly DateTime AcceptedAt = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

        private readonly IAuthDbContext _db = Substitute.For<IAuthDbContext>();
        private readonly IPasswordHasher<User> _hasher = Substitute.For<IPasswordHasher<User>>();
        private readonly ICacheKeyFactory _cacheKeyFactory = Substitute.For<ICacheKeyFactory>();
        private readonly ICacheService _cache = Substitute.For<ICacheService>();
        private readonly TenantRequest _request = CreateProvisioningRequest(Code);

        public TenantSetupCommandHandlerTests()
        {
            var requests = MockDbSetHelper.CreateMockDbSet(new List<TenantRequest> { _request });
            var tenants = MockDbSetHelper.CreateMockDbSet(new List<Tenant>());
            var users = MockDbSetHelper.CreateMockDbSet(new List<User>());
            var memberships = MockDbSetHelper.CreateMockDbSet(new List<TenantMembership>());

            _db.TenantRequests.Returns(requests);
            _db.Tenants.Returns(tenants);
            _db.Users.Returns(users);
            _db.TenantMemberships.Returns(memberships);
            _hasher.HashPassword(null!, Password).Returns("hashed-password");
            _cacheKeyFactory.ById<TenantRequestDto>(_request.Id).Returns("request-key");
        }

        [Fact]
        public async Task Should_CreateActiveTenantOwnerAndMembership_When_RequestAndCodeAreValid()
        {
            var result = await Handle();

            result.TenantName.Should().Be("Contoso");
            result.TenantSlug.Should().Be("contoso");
            result.TenantUsername.Should().Be("john.owner");
            result.TenantOwnerEmail.Should().Be("john@contoso.com");
            result.Role.Should().Be(TenantRole.Admin);
            result.TenantStatus.Should().Be(TenantStatus.Active);
            result.TenantRequestStatus.Should().Be(TenantRequestStatus.Completed);

            _db.Tenants.Received(1).Add(Arg.Is<Tenant>(tenant =>
                tenant.Id == result.TenantId &&
                tenant.Name == "Contoso" &&
                tenant.Slug == "contoso" &&
                tenant.Status == TenantStatus.Active));

            _db.Users.Received(1).Add(Arg.Is<User>(user =>
                user.Id == result.UserId &&
                user.Name == "John Doe" &&
                user.Username == "john.owner" &&
                user.Email == "john@contoso.com" &&
                user.PasswordHash == "hashed-password" &&
                user.IsActive));

            _db.TenantMemberships.Received(1).Add(Arg.Is<TenantMembership>(membership =>
                membership.TenantId == result.TenantId &&
                membership.UserId == result.UserId &&
                membership.Role == TenantRole.Admin &&
                membership.IsActive));

            _hasher.Received(1).HashPassword(null!, Password);
            _request.Status.Should().Be(TenantRequestStatus.Completed);
            _request.TenantId.Should().Be(result.TenantId);
            await _cache.Received(1).RemoveAsync("request-key");
        }

        [Fact]
        public async Task Should_ThrowNotFound_When_CodeIsUnknown()
        {
            var requests = MockDbSetHelper.CreateMockDbSet(new List<TenantRequest>());
            _db.TenantRequests.Returns(requests);

            var act = () => Handle("unknown-code");

            (await act.Should().ThrowAsync<EntityNotFoundException>())
                .Which.Message.Should().NotContain("unknown-code");
        }

        [Fact]
        public async Task Should_ThrowInvalidInvitationState_When_InvitationIsNotAccepted()
        {
            var request = TenantRequest.Create("Other", "other", "Jane Doe", "jane@other.com", "1234567890");
            request.UpdateStatus(TenantRequestStatus.Invited, new TenantRequestDecider("admin-oid", "admin@contoso.com"));
            request.CreateInvitation(Hash.ComputeSha256Hash(Code), AcceptedAt, TimeSpan.FromDays(7));
            request.UpdateStatus(TenantRequestStatus.Provisioning);
            var requests = MockDbSetHelper.CreateMockDbSet(new List<TenantRequest> { request });
            _db.TenantRequests.Returns(requests);

            var act = () => Handle();

            await act.Should().ThrowAsync<InvalidInvitationStateException>();
            await AssertNothingAddedAsync();
        }

        [Fact]
        public async Task Should_ThrowConflictForSlug_When_TenantSlugAlreadyExists()
        {
            var existingTenant = Tenant.Create("Existing Contoso", "contoso");
            var tenants = MockDbSetHelper.CreateMockDbSet(new List<Tenant> { existingTenant });
            _db.Tenants.Returns(tenants);

            var act = () => Handle();

            (await act.Should().ThrowAsync<TenantSetupConflictException>())
                .Which.Property.Should().Be("slug");
            await AssertNothingAddedAsync();
        }

        [Fact]
        public async Task Should_ThrowConflictForUsername_When_UsernameAlreadyExists()
        {
            var existingUser = User.CreateActive("Existing Owner", "john.owner", "other@contoso.com", "hash");
            var users = MockDbSetHelper.CreateMockDbSet(new List<User> { existingUser });
            _db.Users.Returns(users);

            var act = () => Handle();

            (await act.Should().ThrowAsync<TenantSetupConflictException>())
                .Which.Property.Should().Be("username");
            await AssertNothingAddedAsync();
        }

        [Fact]
        public async Task Should_ThrowConflictForEmail_When_EmailAlreadyExists()
        {
            var existingUser = User.CreateActive("Existing Owner", "other.owner", "john@contoso.com", "hash");
            var users = MockDbSetHelper.CreateMockDbSet(new List<User> { existingUser });
            _db.Users.Returns(users);

            var act = () => Handle();

            (await act.Should().ThrowAsync<TenantSetupConflictException>())
                .Which.Property.Should().Be("email");
            await AssertNothingAddedAsync();
        }

        [Fact]
        public async Task Should_ThrowStatusConflict_When_RequestIsAlreadyCompleted()
        {
            _request.Complete(Guid.NewGuid());
            // As after a real setup: the tenant already uses the slug.
            var tenants = MockDbSetHelper.CreateMockDbSet(new List<Tenant> { Tenant.Create("Contoso", "contoso") });
            _db.Tenants.Returns(tenants);

            var act = () => Handle();

            (await act.Should().ThrowAsync<TenantSetupConflictException>())
                .Which.Property.Should().Be("status");
            await AssertNothingAddedAsync();
        }

        private Task<Application.Features.TenantSetup.DTO.TenantSetupDto> Handle(string code = Code) =>
            new TenantSetupCommandHandler(_db, _hasher, new TenantSetupService(_db, _cacheKeyFactory, _cache))
                .Handle(new TenantSetupCommand(code, "John Doe", "john.owner", Password), TestContext.Current.CancellationToken);

        private async Task AssertNothingAddedAsync()
        {
            _db.Tenants.DidNotReceive().Add(Arg.Any<Tenant>());
            _db.Users.DidNotReceive().Add(Arg.Any<User>());
            _db.TenantMemberships.DidNotReceive().Add(Arg.Any<TenantMembership>());
            await Task.CompletedTask;
        }

        private static TenantRequest CreateProvisioningRequest(string code)
        {
            var request = TenantRequest.Create("Contoso", "contoso", "John Doe", "john@contoso.com", "1234567890");
            request.UpdateStatus(TenantRequestStatus.Invited, new TenantRequestDecider("admin-oid", "admin@contoso.com"));
            request.CreateInvitation(Hash.ComputeSha256Hash(code), AcceptedAt, TimeSpan.FromDays(7));
            request.AcceptInvitation(AcceptedAt);
            return request;
        }
    }
}
