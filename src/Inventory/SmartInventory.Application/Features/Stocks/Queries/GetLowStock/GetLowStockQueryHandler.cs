using Microsoft.EntityFrameworkCore;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Models;
using SmartInventory.Application.Common.Paging;
using SmartInventory.Application.Features.Stocks.DTO;

namespace SmartInventory.Application.Features.Stocks.Queries.GetLowStock
{
    // Not cached on purpose: stock changes with every movement.
    public class GetLowStockQueryHandler(IApplicationDbContext db)
        : IQueryHandler<GetLowStockQuery, PagedResult<LowStockDto>>
    {
        public async Task<PagedResult<LowStockDto>> Handle(GetLowStockQuery query, CancellationToken cancellationToken)
        {
            // It starts from the products, not from the stock: a product without stock rows has 0 available and is low.
            // A reorder point of 0 is the default value and means that none was set.
            var lowStock = db.Products
                .AsNoTracking()
                .Where(product => product.IsActive && product.ReorderPoint > 0)
                .Select(product => new
                {
                    Product = product,
                    Available = db.Stocks.Where(row => row.ProductId == product.Id).Sum(row => row.QuantityAvailable)
                })
                .Where(low => low.Available <= low.Product.ReorderPoint);

            var totalCount = await lowStock.CountAsync(cancellationToken);

            var items = await lowStock
                .OrderByDescending(low => low.Product.ReorderPoint - low.Available)
                .ThenBy(low => low.Product.SKU)
                .TakePage(query.PageNumber, query.PageSize)
                .Select(low => new LowStockDto
                {
                    ProductId = low.Product.Id,
                    SKU = low.Product.SKU,
                    ProductName = low.Product.Name,
                    UnitOfMeasure = low.Product.UnitOfMeasure,
                    QuantityAvailable = low.Available,
                    MinimumStockLevel = low.Product.MinimumStockLevel,
                    ReorderPoint = low.Product.ReorderPoint,
                    ReorderQuantity = low.Product.ReorderQuantity,
                    IsBelowMinimum = low.Available < low.Product.MinimumStockLevel
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<LowStockDto>(items, totalCount, query.PageNumber, query.PageSize);
        }
    }
}
