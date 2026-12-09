using FluentAssertions;
using SmartInventory.Provisioning.Application.Features.TenantRequests.Queries;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.FeatureValidators
{
    public class GetTenantRequestsQueryValidatorTests
    {
        private readonly GetTenantRequestsQueryValidator _validator = new();

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Requested")]
        [InlineData("invited")]
        [InlineData("REJECTED")]
        public void Should_BeValid_When_StatusIsEmptyOrKnown(string? status)
        {
            var result = _validator.Validate(new GetTenantRequestsQuery(status));

            result.IsValid.Should().BeTrue();
        }

        [Theory]
        [InlineData("unknown")]
        [InlineData("1")]
        public void Should_BeInvalid_When_StatusIsUnknown(string status)
        {
            var result = _validator.Validate(new GetTenantRequestsQuery(status));

            result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(GetTenantRequestsQuery.Status));
        }

        [Theory]
        [InlineData(0, 20, nameof(GetTenantRequestsQuery.PageNumber))]
        [InlineData(1, 0, nameof(GetTenantRequestsQuery.PageSize))]
        [InlineData(1, 101, nameof(GetTenantRequestsQuery.PageSize))]
        public void Should_BeInvalid_When_PagingIsOutOfRange(int pageNumber, int pageSize, string property)
        {
            var result = _validator.Validate(new GetTenantRequestsQuery(null, pageNumber, pageSize));

            result.Errors.Should().ContainSingle(e => e.PropertyName == property);
        }
    }
}
