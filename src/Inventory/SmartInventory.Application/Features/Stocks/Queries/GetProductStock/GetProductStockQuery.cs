using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Features.Stocks.DTO;

namespace SmartInventory.Application.Features.Stocks.Queries.GetProductStock
{
    public record GetProductStockQuery(Guid ProductId) : IQuery<ProductStockDto>;
}
