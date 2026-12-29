using System.Security.Claims;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using SmartInventory.API.Middleware;
using SmartInventory.API.Services;
using SmartInventory.API.Settings;
using SmartInventory.Application.Common.Exceptions;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Tenants;
using SmartInventory.Application.Features.Tenants.Queries;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.UnitTests.Auth
{
    public class TenantContextMiddlewareTests
    {
        private readonly User _user = User.CreateActive("John Doe", "john.doe", "john@contoso.com", "hash");
        private readonly Tenant _tenant = SessionTestData.CreateTenant("contoso");
        private readonly TenantContext _tenantContext = new();
        private bool _nextCalled;

        [Fact]
        public async Task Should_InitializeTheTenantContext_When_UserAndMembershipAreActive()
        {
            await Invoke();

            _nextCalled.Should().BeTrue();
            _tenantContext.IsAvailable.Should().BeTrue();
            _tenantContext.TenantId.Should().Be(_tenant.Id);
        }

        [Fact]
        public async Task Should_ThrowAccessDeniedAndNotCallNext_When_UserIsInactive()
        {
            _user.IsActive = false;

            var act = Invoke;

            var exception = (await act.Should().ThrowAsync<TenantException>()).Which;
            exception.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
            exception.ErrorCode.Should().Be(TenantErrorCodes.AccessDenied);
            _nextCalled.Should().BeFalse();
            _tenantContext.IsAvailable.Should().BeFalse();
        }

        // The real query handler answers the query, so the tests also cover how UserIsActive is mapped.
        private async Task Invoke()
        {
            var db = Substitute.For<IAuthDbContext>();
            var memberships = MockDbSetHelper.CreateMockDbSet(new List<TenantMembership> { SessionTestData.CreateMembership(_tenant, _user) });
            db.TenantMemberships.Returns(memberships);
            var mediator = Substitute.For<IMediator>();
            mediator.Send(Arg.Any<GetTenantMembershipsQuery>(), Arg.Any<CancellationToken>())
                .Returns(call => new GetTenantMembershipsQueryHandler(db).Handle(call.Arg<GetTenantMembershipsQuery>(), call.Arg<CancellationToken>()));
            var currentUser = Substitute.For<ICurrentUserService>();
            currentUser.UserId.Returns(_user.Id);

            var context = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(TenantConstants.TenantIdClaimType, _tenant.Id.ToString()),
                    new Claim(TenantConstants.TenantRoleClaimType, nameof(TenantRole.Member))
                ], "Test"))
            };
            context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(), "protected"));

            var middleware = new TenantContextMiddleware(_ =>
            {
                _nextCalled = true;
                return Task.CompletedTask;
            }, NullLogger<TenantContextMiddleware>.Instance);

            await middleware.InvokeAsync(context, _tenantContext, mediator, currentUser,
                Options.Create(new TenantResolutionSettings { BaseDomain = "smartinventory.test", SlugHeaderName = "X-Tenant-Slug" }));
        }
    }
}
