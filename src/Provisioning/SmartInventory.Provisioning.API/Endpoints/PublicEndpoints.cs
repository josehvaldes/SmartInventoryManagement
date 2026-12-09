using FluentValidation;
using MediatR;
using Mapster;
using SmartInventory.Provisioning.API.Services;
using SmartInventory.Provisioning.API.Validators;
using SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.CreateTenantRequest;
using SmartInventory.Provisioning.Contracts.Requests;
using SmartInventory.Provisioning.Contracts.Responses;

namespace SmartInventory.Provisioning.API.Endpoints
{
    public static class PublicEndpoints
    {
        public static void MapPublicEndpoints(this IEndpointRouteBuilder app)
        {
            // Map public-related endpoints here
            app.MapPost("/public/tenantrequest", async (
                IMediator mediator,
                ILinkService linkService,
                CreateTenantRequest postTenantRequest, 
                IValidator<CreateTenantRequest> validator) => { 
                
                var validationResult = validator.Validate(postTenantRequest);
                validationResult.ThrowIfInvalid();

                var command = new CreateTenantRequestCommand(
                    postTenantRequest.TenantName, postTenantRequest.Slug, 
                    postTenantRequest.OwnerName, postTenantRequest.OwnerEmail,
                    postTenantRequest.PhoneNumber);

                var result = await mediator.Send(command);

                var links = linkService.GetTenantRequestLinks(result.Id);

                // No invitation code: the requester must not receive it (Feature 0001).
                TenantRequestResponse response = result.Adapt<TenantRequestResponse>();
                response.Links = links;

                return TypedResults.Created($"/tenantrequest/{response.Id}", response);
            }).WithName("CreateTenantRequest");
        }
    }
}
