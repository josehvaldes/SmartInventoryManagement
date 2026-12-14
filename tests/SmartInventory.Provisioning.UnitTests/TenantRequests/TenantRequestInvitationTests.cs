using FluentAssertions;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Exceptions;
using SmartInventory.Domain.Identity;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.TenantRequests
{
    // TenantRequest.CreateInvitation and TenantRequest.AcceptInvitation (Feature 0002).
    public class TenantRequestInvitationTests
    {
        private static readonly TenantRequestDecider Admin = new("admin-oid", "admin@contoso.com");
        private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        private static readonly TimeSpan SevenDays = TimeSpan.FromDays(7);
        private const string CodeHash = "ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789";

        [Fact]
        public void Should_CreateInvitationForRequest_When_RequestIsInvited()
        {
            var request = CreateInvitedRequest();

            var invitation = request.CreateInvitation(CodeHash, Now, SevenDays);

            request.Invitation.Should().BeSameAs(invitation);
            invitation.TenantRequestId.Should().Be(request.Id);
            invitation.ExpiresAt.Should().Be(Now.Add(SevenDays));
        }

        [Fact]
        public void Should_Throw_When_CreatingSecondInvitation()
        {
            var request = CreateInvitedRequest();
            var first = request.CreateInvitation(CodeHash, Now, SevenDays);

            var act = () => request.CreateInvitation("OTHERHASH", Now, SevenDays);

            act.Should().Throw<InvalidInvitationStateException>();
            request.Invitation.Should().BeSameAs(first);
        }

        [Fact]
        public void Should_Throw_When_CreatingInvitationForRequestThatIsNotInvited()
        {
            var request = CreateRequest();

            var act = () => request.CreateInvitation(CodeHash, Now, SevenDays);

            act.Should().Throw<InvalidInvitationStateException>();
            request.Invitation.Should().BeNull();
        }

        [Fact]
        public void Should_MoveToProvisioning_When_InvitationAcceptedBeforeExpiration()
        {
            var request = CreateRequestWithInvitation();

            var result = request.AcceptInvitation(Now.AddDays(1));

            result.Should().Be(InvitationAcceptanceResult.Accepted);
            request.Status.Should().Be(TenantRequestStatus.Provisioning);
            request.Invitation!.AcceptedAt.Should().Be(Now.AddDays(1));
        }

        [Fact]
        public void Should_ReturnAlreadyAcceptedWithoutChanges_When_AcceptedTwice()
        {
            var request = CreateRequestWithInvitation();
            request.AcceptInvitation(Now.AddDays(1));

            // Also after the expiration date: an accepted invitation stays accepted.
            var result = request.AcceptInvitation(Now.AddDays(10));

            result.Should().Be(InvitationAcceptanceResult.AlreadyAccepted);
            request.Status.Should().Be(TenantRequestStatus.Provisioning);
            request.Invitation!.AcceptedAt.Should().Be(Now.AddDays(1));
        }

        [Fact]
        public void Should_ReturnAlreadyAccepted_When_RequestIsCompleted()
        {
            var request = CreateRequestWithInvitation();
            request.AcceptInvitation(Now.AddDays(1));
            request.UpdateStatus(TenantRequestStatus.Completed);

            var result = request.AcceptInvitation(Now.AddDays(2));

            result.Should().Be(InvitationAcceptanceResult.AlreadyAccepted);
            request.Status.Should().Be(TenantRequestStatus.Completed);
        }

        [Fact]
        public void Should_MoveToExpired_When_InvitationAcceptedAfterExpiration()
        {
            var request = CreateRequestWithInvitation();

            var result = request.AcceptInvitation(Now.AddDays(7));

            result.Should().Be(InvitationAcceptanceResult.Expired);
            request.Status.Should().Be(TenantRequestStatus.Expired);
            request.Invitation!.IsAccepted.Should().BeFalse();
        }

        [Fact]
        public void Should_ReturnExpiredWithoutChanges_When_RequestIsAlreadyExpired()
        {
            var request = CreateRequestWithInvitation();
            request.AcceptInvitation(Now.AddDays(8));

            var result = request.AcceptInvitation(Now.AddDays(9));

            result.Should().Be(InvitationAcceptanceResult.Expired);
            request.Status.Should().Be(TenantRequestStatus.Expired);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(8)] // Also past the expiration date: revoked wins over expired.
        public void Should_ReturnRevokedWithoutChanges_When_InvitationIsRevoked(int daysLater)
        {
            var request = CreateRequestWithInvitation();
            request.Invitation!.MarkAsRevoked(Now);

            var result = request.AcceptInvitation(Now.AddDays(daysLater));

            result.Should().Be(InvitationAcceptanceResult.Revoked);
            request.Status.Should().Be(TenantRequestStatus.Invited);
            request.Invitation!.IsAccepted.Should().BeFalse();
        }

        [Fact]
        public void Should_Throw_When_AcceptingRequestWithoutInvitation()
        {
            var request = CreateInvitedRequest();

            var act = () => request.AcceptInvitation(Now);

            act.Should().Throw<InvalidInvitationStateException>();
            request.Status.Should().Be(TenantRequestStatus.Invited);
        }

        private static TenantRequest CreateRequest() =>
            TenantRequest.Create("Test Tenant", "test-tenant", "John Doe", "john@test.com", "1234567890");

        private static TenantRequest CreateInvitedRequest()
        {
            var request = CreateRequest();
            request.UpdateStatus(TenantRequestStatus.Invited, Admin);
            return request;
        }

        private static TenantRequest CreateRequestWithInvitation()
        {
            var request = CreateInvitedRequest();
            request.CreateInvitation(CodeHash, Now, SevenDays);
            return request;
        }
    }
}
