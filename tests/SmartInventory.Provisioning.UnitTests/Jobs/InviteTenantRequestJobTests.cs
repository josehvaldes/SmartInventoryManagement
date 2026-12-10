using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Models;
using SmartInventory.Provisioning.Application.Common.Security;
using SmartInventory.Provisioning.Jobs;
using SmartInventory.Provisioning.Jobs.Settings;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.Jobs
{
    public class InviteTenantRequestJobTests
    {
        private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        private static readonly TenantRequestDecider Admin = new("admin-oid", "admin@contoso.com");

        private readonly IAuthDbContext _db = Substitute.For<IAuthDbContext>();
        private readonly IEmailGenerator _emailGenerator = Substitute.For<IEmailGenerator>();
        private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
        private readonly TimeProvider _timeProvider = Substitute.For<TimeProvider>();
        private readonly TenantRequest _request =
            TenantRequest.Create("Contoso", "contoso", "John Doe", "john@contoso.com", "1234567890");
        private readonly EmailMessage _message = new("john@contoso.com", "subject", "body");

        public InviteTenantRequestJobTests()
        {
            // Assign the mock DbSets to variables before Returns (NSubstitute pitfall).
            var requests = MockDbSetHelper.CreateMockDbSet(new List<TenantRequest> { _request });
            var invitations = MockDbSetHelper.CreateMockDbSet(new List<TenantInvitation>());
            _db.TenantRequests.Returns(requests);
            _db.TenantInvitations.Returns(invitations);
            _timeProvider.GetUtcNow().Returns(new DateTimeOffset(Now));
            _emailGenerator.GenerateTenantInvitation(default!, default!, default).ReturnsForAnyArgs(_message);
        }

        [Fact]
        public async Task Should_CreateInvitationAndSendEmail_When_RequestIsInvited()
        {
            _request.UpdateStatus(TenantRequestStatus.Invited, Admin);

            await CreateJob().ExecuteAsync(_request.Id);

            var invitation = _request.Invitation;
            invitation.Should().NotBeNull();
            invitation!.ExpiresAt.Should().Be(Now.AddDays(7));
            _db.TenantInvitations.Received(1).Add(invitation);
            Received.InOrder(() =>
            {
                _emailSender.SendAsync(_message, Arg.Any<CancellationToken>());
                _db.SaveChangesAsync(Arg.Any<CancellationToken>());
            });
        }

        [Fact]
        public async Task Should_LinkToUiWithCodeMatchingStoredHash_When_RequestIsInvited()
        {
            _request.UpdateStatus(TenantRequestStatus.Invited, Admin);

            await CreateJob().ExecuteAsync(_request.Id);

            var call = _emailGenerator.ReceivedCalls().Single();
            var activationUrl = (string)call.GetArguments()[1]!;
            activationUrl.Should().StartWith("http://localhost:5173/provisioning?code=");
            var code = Uri.UnescapeDataString(activationUrl["http://localhost:5173/provisioning?code=".Length..]);
            _request.Invitation!.InvitationCodeHash.Should().Be(Hash.ComputeSha256Hash(code));
            call.GetArguments()[0].Should().BeSameAs(_request);
            call.GetArguments()[2].Should().Be(Now.AddDays(7));
        }

        [Fact]
        public async Task Should_DoNothing_When_RequestIsNotFound()
        {
            await CreateJob().ExecuteAsync(Guid.NewGuid());

            await AssertNothingSentOrSavedAsync();
        }

        [Fact]
        public async Task Should_DoNothing_When_RequestIsNotInvited()
        {
            await CreateJob().ExecuteAsync(_request.Id);

            _request.Invitation.Should().BeNull();
            await AssertNothingSentOrSavedAsync();
        }

        [Fact]
        public async Task Should_SkipRetry_When_InvitationAlreadyExists()
        {
            _request.UpdateStatus(TenantRequestStatus.Invited, Admin);
            var existing = _request.CreateInvitation("EXISTINGHASH", Now.AddHours(-1), TimeSpan.FromDays(7));

            await CreateJob().ExecuteAsync(_request.Id);

            _request.Invitation.Should().BeSameAs(existing);
            await AssertNothingSentOrSavedAsync();
        }

        [Fact]
        public async Task Should_NotSave_When_SendingFails()
        {
            _request.UpdateStatus(TenantRequestStatus.Invited, Admin);
            _emailSender.SendAsync(default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("SMTP down")));

            var act = () => CreateJob().ExecuteAsync(_request.Id);

            // The job fails so Hangfire retries it; nothing was saved, so the retry creates a new invitation.
            await act.Should().ThrowAsync<InvalidOperationException>();
            await _db.DidNotReceiveWithAnyArgs().SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        private InviteTenantRequestJob CreateJob() => new(
            NullLogger<InviteTenantRequestJob>.Instance,
            _db,
            _emailGenerator,
            _emailSender,
            Options.Create(new TenantInvitationSettings { TimeToLiveDays = 7, RedirectUrl = "http://localhost:5173/" }),
            _timeProvider);

        private async Task AssertNothingSentOrSavedAsync()
        {
            _db.TenantInvitations.DidNotReceiveWithAnyArgs().Add(default!);
            await _emailSender.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
            await _db.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
        }
    }
}
