using Mapster;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Application.Common.Cache;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Models;
using SmartInventory.Application.Common.Paging;
using SmartInventory.Application.Features.Warehouses.DTO;

namespace SmartInventory.Application.Features.Warehouses.Queries.GetAllWarehouses
{
    public class GetAllWarehousesQueryHandler(IApplicationDbContext db,
        ICacheKeyFactory cacheKeyFactory, 
        ICacheService cache)
        : IQueryHandler<GetAllWarehousesQuery, PagedResult<WarehouseDto>>
    {
        public async Task<PagedResult<WarehouseDto>> Handle(GetAllWarehousesQuery request, CancellationToken cancellationToken)
        {
            var totalCount = await db.Warehouses.CountAsync(cancellationToken);

            // The code is unique in a tenant, so the order is always the same.
            var warehouses = await db.Warehouses
                .AsNoTracking()
                .OrderBy(warehouse => warehouse.Code)
                .TakePage(request.PageNumber, request.PageSize)
                .ToListAsync(cancellationToken);

            var warehouseDtos = warehouses.Adapt<List<WarehouseDto>>();
            var tasks = warehouseDtos.Select(x => cache.SetAsync(cacheKeyFactory.ById<WarehouseDto>(x.Id), x, TimeSpan.FromMinutes(5)));
            await Task.WhenAll(tasks);

            return new PagedResult<WarehouseDto>(warehouseDtos, totalCount, request.PageNumber, request.PageSize);
        }
    }
}
