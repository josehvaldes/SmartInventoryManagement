using Mapster;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Application.Common.Cache;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Models;
using SmartInventory.Application.Common.Paging;
using SmartInventory.Application.Features.Products.DTO;
using SmartInventory.Domain.Entities;

namespace SmartInventory.Application.Features.Products.Queries.GetAllProducts
{
    public class GetAllProductsQueryHandler(IApplicationDbContext db,
        ICacheKeyFactory cacheKeyFactory, 
        ICacheService cache)
        : IQueryHandler<GetAllProductsQuery, PagedResult<ProductDto>>
    {
        public async Task<PagedResult<ProductDto>> Handle(GetAllProductsQuery query, CancellationToken cancellationToken)
        {
            var filtered = ApplyFilters(db.Products.AsNoTracking(), query);

            var totalCount = await filtered.CountAsync(cancellationToken);

            // The SKU is unique in a tenant, so the order is always the same.
            var products = await filtered
                .OrderBy(product => product.SKU)
                .TakePage(query.PageNumber, query.PageSize)
                .ToListAsync(cancellationToken);

            var productDtos = products.Adapt<List<ProductDto>>();
            var tasks = productDtos.Select(x => cache.SetAsync(cacheKeyFactory.ById<ProductDto>(x.Id), x, TimeSpan.FromMinutes(5)));
            await Task.WhenAll(tasks);

            return new PagedResult<ProductDto>(productDtos, totalCount, query.PageNumber, query.PageSize);
        }

        private static IQueryable<Product> ApplyFilters(IQueryable<Product> products, GetAllProductsQuery query)
        {
            if (!string.IsNullOrWhiteSpace(query.Search))
                products = products.Where(product => product.SKU.Contains(query.Search) || product.Name.Contains(query.Search));

            if (query.Category is not null)
                products = products.Where(product => product.Category == query.Category);

            if (query.IsActive is not null)
                products = products.Where(product => product.IsActive == query.IsActive);

            return products;
        }
    }
}
