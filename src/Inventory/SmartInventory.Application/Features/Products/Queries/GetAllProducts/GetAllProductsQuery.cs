using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Models;
using SmartInventory.Application.Features.Products.DTO;
using SmartInventory.Domain.Enums;

namespace SmartInventory.Application.Features.Products.Queries.GetAllProducts
{
    /// <summary>Lists products by SKU. The filters are optional and combined with AND.</summary>
    public record GetAllProductsQuery(
        int PageNumber,
        int PageSize,
        string? Search = null,
        ProductCategory? Category = null,
        bool? IsActive = null
    ) : IQuery<PagedResult<ProductDto>>;
}
