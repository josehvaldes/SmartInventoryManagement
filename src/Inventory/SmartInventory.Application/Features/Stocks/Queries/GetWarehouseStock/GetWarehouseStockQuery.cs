using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Models;
using SmartInventory.Application.Features.Stocks.DTO;

namespace SmartInventory.Application.Features.Stocks.Queries.GetWarehouseStock
{
    public record GetWarehouseStockQuery(Guid WarehouseId, int PageNumber, int PageSize) : IQuery<PagedResult<WarehouseStockDto>>;
}
