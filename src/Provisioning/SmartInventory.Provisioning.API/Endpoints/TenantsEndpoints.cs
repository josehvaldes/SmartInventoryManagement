using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartInventory.Domain.Enums;
using Mapster;
using SmartInventory.Provisioning.API.Authorization;
using SmartInventory.Provisioning.API.Validators;
using SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.UpdateTenantRequestStatus;
using SmartInventory.Provisioning.Application.Features.TenantRequests.Queries;
using SmartInventory.Provisioning.Contracts;
using SmartInventory.Provisioning.Contracts.Requests;
using SmartInventory.Provisioning.Contracts.Responses;

namespace SmartInventory.Provisioning.API.Endpoints
{
    public static class TenantsEndpoints
    {

        public static void MapTenantsEndpoints(this IEndpointRouteBuilder app)
        {
            // Query string: status (optional, defaults to Requested), pageNumber, pageSize.
            app.MapGet("/tenantrequests", async (
                IMediator mediator,
                CancellationToken cancellationToken,
                string? status,
                int pageNumber = 1,
                int pageSize = 20) =>
            {
                var query = new GetTenantRequestsQuery(status, pageNumber, pageSize);
                var result = await mediator.Send(query, cancellationToken);
                return TypedResults.Ok(result.Adapt<PagedResponse<TenantRequestResponse>>());
            })
            .WithName("GetTenantRequests")
            .Produces<PagedResponse<TenantRequestResponse>>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .RequireAuthorization(ProvisioningPolicies.CanManageInvitations);

            app.MapPatch("/tenantrequests/{id:guid}", async (
                Guid id,
                [FromBody] UpdateTenantRequestStatusRequest request,
                IValidator<UpdateTenantRequestStatusRequest> validator,
                IMediator mediator,
                CancellationToken cancellationToken) =>
            {
                var validationResult = await validator.ValidateAsync(request, cancellationToken);
                validationResult.ThrowIfInvalid();

                var command = new UpdateTenantRequestStatusCommand(
                    id,
                    Enum.Parse<TenantRequestStatus>(request.Status.Trim(), ignoreCase: true),
                    request.Reason?.Trim());

                var result = await mediator.Send(command, cancellationToken);
                return TypedResults.Ok(result.Adapt<TenantRequestResponse>());
            })
            .WithName("UpdateTenantRequestStatus")
            .Produces<TenantRequestResponse>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .RequireAuthorization(ProvisioningPolicies.CanReviewTenantRequest);
        }
    }
}
