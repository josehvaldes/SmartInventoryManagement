using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Models;
using SmartInventory.Application.Features.Stocks.DTO;

namespace SmartInventory.Application.Features.Stocks.Queries.GetLowStock
{
    /// <summary>Lists the products that need to be reordered, the largest shortage first.</summary>
    public record GetLowStockQuery(int PageNumber, int PageSize) : IQuery<PagedResult<LowStockDto>>;
}
