using FluentAssertions;
using SmartInventory.Domain.Enums;
using SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.UpdateTenantRequestStatus;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.FeatureValidators
{
    public class UpdateTenantRequestStatusCommandValidatorTests
    {
        private readonly UpdateTenantRequestStatusCommandValidator _validator = new();

        [Theory]
        [InlineData(TenantRequestStatus.Invited, null)]
        [InlineData(TenantRequestStatus.Invited, "Looks good")]
        [InlineData(TenantRequestStatus.Rejected, "Duplicate company")]
        public void Should_BeValid_When_AdminDecision(TenantRequestStatus status, string? reason)
        {
            var result = _validator.Validate(new UpdateTenantRequestStatusCommand(Guid.NewGuid(), status, reason));

            result.IsValid.Should().BeTrue();
        }

        [Theory]
        [InlineData(TenantRequestStatus.Requested)]
        [InlineData(TenantRequestStatus.Provisioning)]
        [InlineData(TenantRequestStatus.Completed)]
        [InlineData(TenantRequestStatus.Expired)]
        public void Should_BeInvalid_When_StatusIsNotAnAdminStatus(TenantRequestStatus status)
        {
            var result = _validator.Validate(new UpdateTenantRequestStatusCommand(Guid.NewGuid(), status, "a reason"));

            result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(UpdateTenantRequestStatusCommand.Status));
        }

        [Fact]
        public void Should_BeInvalid_When_IdIsEmpty()
        {
            var result = _validator.Validate(new UpdateTenantRequestStatusCommand(Guid.Empty, TenantRequestStatus.Invited, null));

            result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(UpdateTenantRequestStatusCommand.Id));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Should_BeInvalid_When_RejectedWithoutReason(string? reason)
        {
            var result = _validator.Validate(new UpdateTenantRequestStatusCommand(Guid.NewGuid(), TenantRequestStatus.Rejected, reason));

            result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(UpdateTenantRequestStatusCommand.Reason))
                .Which.ErrorMessage.Should().Be("A reason is required to reject a tenant request.");
        }

        [Fact]
        public void Should_BeInvalid_When_ReasonIsTooLong()
        {
            var result = _validator.Validate(new UpdateTenantRequestStatusCommand(Guid.NewGuid(), TenantRequestStatus.Invited, new string('r', 501)));

            result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(UpdateTenantRequestStatusCommand.Reason));
        }
    }
}
