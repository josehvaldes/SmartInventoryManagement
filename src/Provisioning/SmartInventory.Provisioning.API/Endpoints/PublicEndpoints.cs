using FluentValidation;
using SmartInventory.Provisioning.API.Validators;
using SmartInventory.Provisioning.Contracts.Requests;
using SmartInventory.Provisioning.Contracts.Responses;

namespace SmartInventory.Provisioning.API.Endpoints
{
    public static class PublicEndpoints
    {
        public static void MapPublicEndpoints(this IEndpointRouteBuilder app)
        {
            // Map public-related endpoints here
            app.MapPost("/public/tenantrequest", (CreateTenantRequest postTenantRequest, 
                IValidator<CreateTenantRequest> validator) => { 
                
                var validationResult = validator.Validate(postTenantRequest);
                validationResult.ThrowIfInvalid();

                TenantRequestResponse response = new TenantRequestResponse
                {
                    Id = Guid.NewGuid(),
                    InvitationCode = "INVITE123",
                    Status = "Pending"
                };

                return Results.Ok(response);
            });
        }
    }
}
