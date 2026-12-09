using FluentAssertions;
using SmartInventory.Provisioning.API.Validators;
using SmartInventory.Provisioning.Contracts.Requests;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.ApiValidators
{
    public class UpdateTenantRequestStatusValidatorTests
    {
        private readonly UpdateTenantRequestStatusValidator _validator = new();

        [Theory]
        [InlineData("Invited", null)]
        [InlineData("invited", "Looks good")]
        [InlineData("Rejected", "Duplicate company")]
        [InlineData("REJECTED", "Duplicate company")]
        public void Should_BeValid_When_AdminStatusWithRequiredReason(string status, string? reason)
        {
            var result = _validator.Validate(new UpdateTenantRequestStatusRequest { Status = status, Reason = reason });

            result.IsValid.Should().BeTrue();
        }

        [Theory]
        [InlineData("Requested")]
        [InlineData("Provisioning")]
        [InlineData("Completed")]
        [InlineData("Expired")]
        [InlineData("1")]
        [InlineData("unknown")]
        public void Should_BeInvalid_When_StatusIsNotAnAdminStatus(string status)
        {
            var result = _validator.Validate(new UpdateTenantRequestStatusRequest { Status = status, Reason = "a reason" });

            result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(UpdateTenantRequestStatusRequest.Status))
                .Which.ErrorMessage.Should().Be("Status must be Invited or Rejected.");
        }

        [Fact]
        public void Should_BeInvalid_When_StatusIsEmpty()
        {
            var result = _validator.Validate(new UpdateTenantRequestStatusRequest { Status = string.Empty });

            result.Errors.Should().Contain(e => e.ErrorMessage == "Status is required.");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Should_BeInvalid_When_RejectedWithoutReason(string? reason)
        {
            var result = _validator.Validate(new UpdateTenantRequestStatusRequest { Status = "Rejected", Reason = reason });

            result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(UpdateTenantRequestStatusRequest.Reason))
                .Which.ErrorMessage.Should().Be("A reason is required to reject a tenant request.");
        }

        [Fact]
        public void Should_BeInvalid_When_ReasonIsTooLong()
        {
            var result = _validator.Validate(new UpdateTenantRequestStatusRequest { Status = "Invited", Reason = new string('r', 501) });

            result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(UpdateTenantRequestStatusRequest.Reason))
                .Which.ErrorMessage.Should().Be("Reason cannot exceed 500 characters.");
        }
    }
}
