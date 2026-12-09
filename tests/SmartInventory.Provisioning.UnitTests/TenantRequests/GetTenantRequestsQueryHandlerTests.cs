using FluentAssertions;
using NSubstitute;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Models;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;
using SmartInventory.Provisioning.Application.Features.TenantRequests.Queries;
using SmartInventory.UnitTests.Common;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.TenantRequests
{
    public class GetTenantRequestsQueryHandlerTests
    {
        private static readonly TenantRequestDecider Admin = new("admin-oid", "admin@contoso.com");
        private readonly IAuthDbContext _db = Substitute.For<IAuthDbContext>();

        [Fact]
        public async Task Should_ReturnRequestedOldestFirst_When_StatusIsNotGiven()
        {
            var newest = CreateRequest("newest", DateTime.UtcNow.AddMinutes(-1));
            var oldest = CreateRequest("oldest", DateTime.UtcNow.AddMinutes(-30));
            var accepted = CreateRequest("accepted", DateTime.UtcNow.AddMinutes(-60));
            accepted.UpdateStatus(TenantRequestStatus.Invited, Admin);
            UseRequests(newest, oldest, accepted);

            var result = await Handle(new GetTenantRequestsQuery(null));

            result.TotalCount.Should().Be(2);
            result.Items.Select(i => i.Slug).Should().ContainInOrder("oldest", "newest");
            result.Items.Should().OnlyContain(i => i.Status == "Requested");
        }

        [Fact]
        public async Task Should_FilterByStatus_When_StatusIsGiven()
        {
            var requested = CreateRequest("requested", DateTime.UtcNow);
            var rejected = CreateRequest("rejected", DateTime.UtcNow);
            rejected.UpdateStatus(TenantRequestStatus.Rejected, Admin, "Duplicate");
            UseRequests(requested, rejected);

            var result = await Handle(new GetTenantRequestsQuery("rejected"));

            result.Items.Should().ContainSingle()
                .Which.Should().Match<TenantRequestDto>(i =>
                    i.Slug == "rejected" && i.Status == "Rejected" && i.DecisionReason == "Duplicate" && i.DecidedBy == Admin.Name);
        }

        [Fact]
        public async Task Should_ReturnRequestedPage_When_Paging()
        {
            var start = DateTime.UtcNow.AddHours(-1);
            UseRequests(Enumerable.Range(0, 5).Select(i => CreateRequest($"tenant-{i}", start.AddMinutes(i))).ToArray());

            var result = await Handle(new GetTenantRequestsQuery(null, PageNumber: 2, PageSize: 2));

            result.TotalCount.Should().Be(5);
            result.TotalPages.Should().Be(3);
            result.Items.Select(i => i.Slug).Should().Equal("tenant-2", "tenant-3");
        }

        private Task<PagedResult<TenantRequestDto>> Handle(GetTenantRequestsQuery query) =>
            new GetTenantRequestsQueryHandler(_db).Handle(query, TestContext.Current.CancellationToken);

        private void UseRequests(params TenantRequest[] requests)
        {
            // Build the substitute before Returns(): NSubstitute can't configure one substitute inside another's Returns().
            var dbSet = MockDbSetHelper.CreateMockDbSet(requests.ToList());
            _db.TenantRequests.Returns(dbSet);
        }

        private static TenantRequest CreateRequest(string slug, DateTime createdAt)
        {
            var request = TenantRequest.Create("Tenant " + slug, slug, "John Doe", "john@test.com", "1234567890");
            typeof(TenantRequest).GetProperty(nameof(TenantRequest.CreatedAt))!.SetValue(request, createdAt);
            return request;
        }
    }
}
