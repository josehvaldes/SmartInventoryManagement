using Microsoft.EntityFrameworkCore;
using SmartInventory.Application.Common.Exceptions;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Features.Stocks.DTO;
using SmartInventory.Domain.Entities;

namespace SmartInventory.Application.Features.Stocks.Queries.GetProductStock
{
    // Not cached on purpose: stock changes with every movement.
    public class GetProductStockQueryHandler(IApplicationDbContext db) : IQueryHandler<GetProductStockQuery, ProductStockDto>
    {
        public async Task<ProductStockDto> Handle(GetProductStockQuery query, CancellationToken cancellationToken)
        {
            var stock = await db.Products
                .AsNoTracking()
                .Where(product => product.Id == query.ProductId)
                .Select(product => new ProductStockDto
                {
                    ProductId = product.Id,
                    SKU = product.SKU,
                    ProductName = product.Name,
                    UnitOfMeasure = product.UnitOfMeasure
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw EntityNotFoundException.For<Product>(query.ProductId);

            var warehouses = await db.Stocks
                .AsNoTracking()
                .Where(row => row.ProductId == query.ProductId)
                .Join(db.Warehouses, row => row.WarehouseId, warehouse => warehouse.Id, (row, warehouse) => new { row, warehouse })
                .OrderBy(joined => joined.warehouse.Code)
                .Select(joined => new ProductWarehouseStockDto
                {
                    WarehouseId = joined.warehouse.Id,
                    WarehouseCode = joined.warehouse.Code,
                    WarehouseName = joined.warehouse.Name,
                    QuantityOnHand = joined.row.QuantityOnHand,
                    QuantityReserved = joined.row.QuantityReserved,
                    QuantityAvailable = joined.row.QuantityAvailable
                })
                .ToListAsync(cancellationToken);

            stock.Warehouses = warehouses;
            stock.TotalOnHand = warehouses.Sum(warehouse => warehouse.QuantityOnHand);
            stock.TotalReserved = warehouses.Sum(warehouse => warehouse.QuantityReserved);
            stock.TotalAvailable = warehouses.Sum(warehouse => warehouse.QuantityAvailable);
            return stock;
        }
    }
}
