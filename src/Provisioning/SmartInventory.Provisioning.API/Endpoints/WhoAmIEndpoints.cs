using Microsoft.AspNetCore.Authorization;
using SmartInventory.Provisioning.API.Authorization;
using SmartInventory.Provisioning.Contracts.Responses;
using System.Security.Claims;

namespace SmartInventory.Provisioning.API.Endpoints
{
    public static class WhoAmIEndpoints
    {
        public static void MapWhoAmIEndpoints(this IEndpointRouteBuilder app)
        {
            app.MapGet("/whoami", async (
                ClaimsPrincipal user,
                IAuthorizationService authorizationService,
                FeatureMapping featureMapping) =>
            {
                var grantedPolicies = new List<string>();
                foreach (var policy in featureMapping.CapabilitiesByPolicy.Keys)
                {
                    if ((await authorizationService.AuthorizeAsync(user, policy)).Succeeded)
                    {
                        grantedPolicies.Add(policy);
                    }
                }

                return TypedResults.Ok(new WhoAmIResponse
                {
                    User = WhoAmIClaims.GetUser(user),
                    Roles = WhoAmIClaims.GetRoles(user),
                    Capabilities = CapabilityResolver.Resolve(grantedPolicies, featureMapping),
                });
            })
            .WithName("GetWhoAmI")
            .Produces<WhoAmIResponse>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization(ProvisioningPolicies.CanAccessProvisioning);
        }
    }
}
