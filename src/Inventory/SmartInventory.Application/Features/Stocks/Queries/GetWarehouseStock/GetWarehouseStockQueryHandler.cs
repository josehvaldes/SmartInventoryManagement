using Microsoft.EntityFrameworkCore;
using SmartInventory.Application.Common.Exceptions;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Models;
using SmartInventory.Application.Common.Paging;
using SmartInventory.Application.Features.Stocks.DTO;
using SmartInventory.Domain.Entities;

namespace SmartInventory.Application.Features.Stocks.Queries.GetWarehouseStock
{
    // Not cached on purpose: stock changes with every movement.
    public class GetWarehouseStockQueryHandler(IApplicationDbContext db)
        : IQueryHandler<GetWarehouseStockQuery, PagedResult<WarehouseStockDto>>
    {
        public async Task<PagedResult<WarehouseStockDto>> Handle(GetWarehouseStockQuery query, CancellationToken cancellationToken)
        {
            if (!await db.Warehouses.AnyAsync(warehouse => warehouse.Id == query.WarehouseId, cancellationToken))
                throw EntityNotFoundException.For<Warehouse>(query.WarehouseId);

            var stock = db.Stocks
                .AsNoTracking()
                .Where(row => row.WarehouseId == query.WarehouseId)
                .Join(db.Products, row => row.ProductId, product => product.Id, (row, product) => new { row, product });

            var totalCount = await stock.CountAsync(cancellationToken);

            // One row per product in a warehouse, so the SKU gives a fixed order.
            var items = await stock
                .OrderBy(joined => joined.product.SKU)
                .TakePage(query.PageNumber, query.PageSize)
                .Select(joined => new WarehouseStockDto
                {
                    ProductId = joined.product.Id,
                    SKU = joined.product.SKU,
                    ProductName = joined.product.Name,
                    UnitOfMeasure = joined.product.UnitOfMeasure,
                    QuantityOnHand = joined.row.QuantityOnHand,
                    QuantityReserved = joined.row.QuantityReserved,
                    QuantityAvailable = joined.row.QuantityAvailable
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<WarehouseStockDto>(items, totalCount, query.PageNumber, query.PageSize);
        }
    }
}
