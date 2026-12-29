using FluentAssertions;
using Mapster;
using SmartInventory.Provisioning.API.Mappings;
using SmartInventory.Provisioning.Application.Common.Models;
using SmartInventory.Domain.Enums;
using SmartInventory.Provisioning.Application.Features.TenantInvitations.DTO;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;
using SmartInventory.Provisioning.Contracts;
using SmartInventory.Provisioning.Contracts.Responses;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.Mappings
{
    public class MappingConfigTests
    {
        public MappingConfigTests()
        {
            MappingConfig.RegisterMappings();
        }

        [Fact]
        public void Should_CompileAllMappings_When_Registered()
        {
            var act = () => TypeAdapterConfig.GlobalSettings.Compile();

            act.Should().NotThrow();
        }

        [Fact]
        public void Should_MapEveryField_When_MappingTenantRequestDtoToResponse()
        {
            var dto = CreateDto();

            var response = dto.Adapt<TenantRequestResponse>();

            response.Should().BeEquivalentTo(dto, options => options
                .Excluding(d => d.ErrorMessage)
                .Excluding(d => d.DecidedById));
            response.Links.Should().BeEmpty();
        }

        [Fact]
        public void Should_MapRequestIdAndStatus_When_MappingAcceptInvitationResult()
        {
            var dto = new AcceptTenantInvitationResultDto
            {
                TenantRequestId = Guid.NewGuid(),
                Status = "Provisioning",
                Result = InvitationAcceptanceResult.Accepted,
                OwnerHasAccount = true
            };

            var response = dto.Adapt<AcceptTenantInvitationResponse>();

            response.TenantRequestId.Should().Be(dto.TenantRequestId);
            response.Status.Should().Be("Provisioning");
            response.OwnerHasAccount.Should().BeTrue();
        }

        [Fact]
        public void Should_MapItemsAndPaging_When_MappingPagedResult()
        {
            var page = new PagedResult<TenantRequestDto>([CreateDto(), CreateDto()], TotalCount: 5, PageNumber: 2, PageSize: 2);

            var response = page.Adapt<PagedResponse<TenantRequestResponse>>();

            response.Items.Should().HaveCount(2);
            response.Items[0].Slug.Should().Be("test-tenant");
            response.TotalCount.Should().Be(5);
            response.PageNumber.Should().Be(2);
            response.PageSize.Should().Be(2);
            response.TotalPages.Should().Be(3);
            response.HasPreviousPage.Should().BeTrue();
            response.HasNextPage.Should().BeTrue();
        }

        private static TenantRequestDto CreateDto() => new()
        {
            Id = Guid.NewGuid(),
            TenantName = "Test Tenant",
            Slug = "test-tenant",
            OwnerName = "John Doe",
            OwnerEmail = "john@test.com",
            PhoneNumber = "1234567890",
            Status = "Rejected",
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            DecidedById = "admin-oid",
            DecidedBy = "admin@contoso.com",
            DecidedAt = DateTime.UtcNow,
            DecisionReason = "Duplicate company"
        };
    }
}
