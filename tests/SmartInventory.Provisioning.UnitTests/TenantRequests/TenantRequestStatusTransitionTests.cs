using FluentAssertions;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Events;
using SmartInventory.Domain.Exceptions;
using SmartInventory.Domain.Identity;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.TenantRequests
{
    public class TenantRequestStatusTransitionTests
    {
        private static readonly TenantRequestDecider Admin = new("admin-oid", "admin@contoso.com");

        // Expected transitions, written out independently of the domain's table (ADR 0006).
        private static readonly HashSet<(TenantRequestStatus From, TenantRequestStatus To)> ValidTransitions =
        [
            (TenantRequestStatus.Requested, TenantRequestStatus.Invited),
            (TenantRequestStatus.Requested, TenantRequestStatus.Rejected),
            (TenantRequestStatus.Invited, TenantRequestStatus.Provisioning),
            (TenantRequestStatus.Invited, TenantRequestStatus.Expired),
            (TenantRequestStatus.Provisioning, TenantRequestStatus.Completed),
        ];

        public static TheoryData<TenantRequestStatus, TenantRequestStatus> ValidPairs()
        {
            var data = new TheoryData<TenantRequestStatus, TenantRequestStatus>();
            foreach (var (from, to) in ValidTransitions)
            {
                data.Add(from, to);
            }
            return data;
        }

        public static TheoryData<TenantRequestStatus, TenantRequestStatus> InvalidPairs()
        {
            var data = new TheoryData<TenantRequestStatus, TenantRequestStatus>();
            foreach (var from in Enum.GetValues<TenantRequestStatus>())
            {
                foreach (var to in Enum.GetValues<TenantRequestStatus>())
                {
                    if (!ValidTransitions.Contains((from, to)))
                    {
                        data.Add(from, to);
                    }
                }
            }
            return data;
        }

        [Theory]
        [MemberData(nameof(ValidPairs))]
        public void Should_ChangeStatus_When_TransitionIsAllowed(TenantRequestStatus from, TenantRequestStatus to)
        {
            var request = CreateInStatus(from);

            request.UpdateStatus(to, Admin, "a reason");

            request.Status.Should().Be(to);
        }

        [Theory]
        [MemberData(nameof(InvalidPairs))]
        public void Should_ThrowInvalidStatusTransition_When_TransitionIsNotAllowed(TenantRequestStatus from, TenantRequestStatus to)
        {
            var request = CreateInStatus(from);

            var act = () => request.UpdateStatus(to, Admin, "a reason");

            act.Should().Throw<InvalidStatusTransitionException>()
                .Which.Should().Match<InvalidStatusTransitionException>(e =>
                    e.EntityId == request.Id && e.CurrentStatus == from && e.RequestedStatus == to);
            request.Status.Should().Be(from);
        }

        [Fact]
        public void Should_HaveNoInvitation_When_RequestIsCreated()
        {
            var request = CreateRequest();

            request.Status.Should().Be(TenantRequestStatus.Requested);
            request.Invitation.Should().BeNull();
            request.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
            request.DecidedAt.Should().BeNull();
        }

        [Fact]
        public void Should_RecordDecisionWithoutCreatingInvitation_When_Accepted()
        {
            var request = CreateRequest();

            request.UpdateStatus(TenantRequestStatus.Invited, Admin);

            // The invitation is created later by the invitation job (Feature 0002).
            request.Invitation.Should().BeNull();
            request.DecidedById.Should().Be(Admin.Id);
            request.DecidedBy.Should().Be(Admin.Name);
            request.DecidedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
            request.DecisionReason.Should().BeNull();
        }

        [Fact]
        public void Should_StoreReason_When_AcceptedWithReason()
        {
            var request = CreateRequest();

            request.UpdateStatus(TenantRequestStatus.Invited, Admin, "  Looks good  ");

            request.DecisionReason.Should().Be("Looks good");
        }

        [Fact]
        public void Should_RaiseInvitedEvent_When_Accepted()
        {
            var request = CreateRequest();
            request.ClearDomainEvents();

            request.UpdateStatus(TenantRequestStatus.Invited, Admin);

            request.DomainEvents.Should().ContainSingle()
                .Which.Should().BeOfType<TenantRequestInvitedEvent>()
                .Which.TenantRequest.Should().Match<TenantRequest>(r =>
                    r.Id == request.Id && r.Status == TenantRequestStatus.Invited);
        }

        [Fact]
        public void Should_RecordDecisionWithoutInvitation_When_Rejected()
        {
            var request = CreateRequest();
            request.ClearDomainEvents();

            request.UpdateStatus(TenantRequestStatus.Rejected, Admin, "Duplicate company");

            request.Status.Should().Be(TenantRequestStatus.Rejected);
            request.DecisionReason.Should().Be("Duplicate company");
            request.DecidedById.Should().Be(Admin.Id);
            request.DecidedBy.Should().Be(Admin.Name);
            request.DecidedAt.Should().NotBeNull();
            request.Invitation.Should().BeNull();
            request.DomainEvents.Should().BeEmpty();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Should_Throw_When_RejectedWithoutReason(string? reason)
        {
            var request = CreateRequest();

            var act = () => request.UpdateStatus(TenantRequestStatus.Rejected, Admin, reason);

            act.Should().Throw<ArgumentException>();
            request.Status.Should().Be(TenantRequestStatus.Requested);
        }

        [Theory]
        [InlineData(TenantRequestStatus.Invited)]
        [InlineData(TenantRequestStatus.Rejected)]
        public void Should_Throw_When_DecidedWithoutDecider(TenantRequestStatus status)
        {
            var request = CreateRequest();

            var act = () => request.UpdateStatus(status, null, "a reason");

            act.Should().Throw<ArgumentException>();
            request.Status.Should().Be(TenantRequestStatus.Requested);
            request.DecidedAt.Should().BeNull();
        }

        private static TenantRequest CreateRequest() =>
            TenantRequest.Create("Test Tenant", "test-tenant", "John Doe", "john@test.com", "1234567890");

        private static TenantRequest CreateInStatus(TenantRequestStatus status)
        {
            var request = CreateRequest();
            var path = status switch
            {
                TenantRequestStatus.Requested => Array.Empty<TenantRequestStatus>(),
                TenantRequestStatus.Invited => [TenantRequestStatus.Invited],
                TenantRequestStatus.Rejected => [TenantRequestStatus.Rejected],
                TenantRequestStatus.Provisioning => [TenantRequestStatus.Invited, TenantRequestStatus.Provisioning],
                TenantRequestStatus.Completed => [TenantRequestStatus.Invited, TenantRequestStatus.Provisioning, TenantRequestStatus.Completed],
                TenantRequestStatus.Expired => [TenantRequestStatus.Invited, TenantRequestStatus.Expired],
                _ => throw new ArgumentOutOfRangeException(nameof(status)),
            };
            foreach (var next in path)
            {
                request.UpdateStatus(next, Admin, "setup");
            }
            return request;
        }
    }
}
