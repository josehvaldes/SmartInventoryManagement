using Mapster;
using SmartInventory.Provisioning.Application.Features.TenantRequests.DTO;
using SmartInventory.Provisioning.Application.Features.TenantSetup.DTO;
using SmartInventory.Provisioning.Contracts.Responses;

namespace SmartInventory.Provisioning.API.Mappings
{
    public static class MappingConfig
    {
        public static void RegisterMappings()
        {
            // Links are not part of the DTO; endpoints that expose links set them after mapping.
            // PagedResult<TenantRequestDto> -> PagedResponse<TenantRequestResponse> maps by convention using this rule for the items.
            TypeAdapterConfig<TenantRequestDto, TenantRequestResponse>
                .NewConfig()
                .Ignore(dest => dest.Links);

            TypeAdapterConfig<TenantSetupDto, TenantSetupResponse>
                .NewConfig()
                .Map(dest => dest.Role, src => src.Role.ToString())
                .Map(dest => dest.TenantStatus, src => src.TenantStatus.ToString());
        }
    }
}
