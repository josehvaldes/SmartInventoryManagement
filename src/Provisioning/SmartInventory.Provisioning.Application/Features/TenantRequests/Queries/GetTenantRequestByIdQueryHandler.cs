using Mapster;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Provisioning.Application.Common.Cache;
using SmartInventory.Provisioning.Application.Common.Exceptions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Queries
{
    public class GetTenantRequestByIdQueryHandler(IAuthDbContext db,
        ICacheKeyFactory cacheKeyFactory,
        ICacheService cache) : IQueryHandler<GetTenantRequestByIdQuery, TenantRequestDto>
    {
        public async Task<TenantRequestDto> Handle(GetTenantRequestByIdQuery request, CancellationToken cancellationToken)
        {
            var cacheKey = cacheKeyFactory.ById<TenantRequestDto>(request.Id);
            var cachedTenantRequest = await cache.GetAsync<TenantRequestDto>(cacheKey);
            if (cachedTenantRequest is not null)
            {
                return cachedTenantRequest;
            }

            var tenantRequest = await db.TenantRequests.AsNoTracking()
                .FirstOrDefaultAsync(tr => tr.Id == request.Id, cancellationToken);

            if (tenantRequest is null) 
            {
                throw EntityNotFoundException.For<TenantRequest>(request.Id);
            }
            var tenantRequestDto = tenantRequest.Adapt<TenantRequestDto>();
            await cache.SetAsync(cacheKey, tenantRequestDto, TimeSpan.FromMinutes(5));
            return tenantRequestDto;
        }
    }
}
