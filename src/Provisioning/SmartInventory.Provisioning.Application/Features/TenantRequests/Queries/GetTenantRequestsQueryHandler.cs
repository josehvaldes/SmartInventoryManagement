using Mapster;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Enums;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Models;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Queries
{
    public class GetTenantRequestsQueryHandler(IAuthDbContext db)
        : IQueryHandler<GetTenantRequestsQuery, PagedResult<TenantRequestDto>>
    {
        public async Task<PagedResult<TenantRequestDto>> Handle(GetTenantRequestsQuery request, CancellationToken cancellationToken)
        {
            var status = string.IsNullOrWhiteSpace(request.Status)
                ? TenantRequestStatus.Requested
                : Enum.Parse<TenantRequestStatus>(request.Status, ignoreCase: true);

            var query = db.TenantRequests.AsNoTracking()
                .Where(tr => tr.Status == status);

            var totalCount = await query.CountAsync(cancellationToken);

            // Oldest first: the queue an administrator works through.
            var items = await query
                .OrderBy(tr => tr.CreatedAt)
                .ThenBy(tr => tr.Id)
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync(cancellationToken);

            return new PagedResult<TenantRequestDto>(
                items.Adapt<List<TenantRequestDto>>(),
                totalCount,
                request.PageNumber,
                request.PageSize);
        }
    }
}
