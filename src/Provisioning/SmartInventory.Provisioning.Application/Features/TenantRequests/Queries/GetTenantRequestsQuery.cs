using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Models;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Queries
{
    /// <param name="Status">Status name to filter by (case-insensitive). Null or empty means <c>Requested</c>.</param>
    public record GetTenantRequestsQuery(string? Status, int PageNumber = 1, int PageSize = 20)
        : IQuery<PagedResult<TenantRequestDto>>;
}
