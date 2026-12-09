using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartInventory.Domain.Enums;
using Mapster;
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
            // Map tenant-related endpoints here
            app.MapGet("/tenants", () => "List of tenants").RequireAuthorization();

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
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .RequireAuthorization();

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
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .RequireAuthorization();
        }
    }
}
