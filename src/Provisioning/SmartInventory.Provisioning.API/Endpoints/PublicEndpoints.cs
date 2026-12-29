using FluentValidation;
using MediatR;
using Mapster;
using SmartInventory.Provisioning.API.Services;
using SmartInventory.Provisioning.API.Validators;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SmartInventory.Domain.Enums;
using SmartInventory.Provisioning.Application.Features.TenantInvitations.Commands.AcceptTenantInvitation;
using SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.CreateTenantRequest;
using SmartInventory.Provisioning.Contracts.Requests;
using SmartInventory.Provisioning.Contracts.Responses;
using SmartInventory.Provisioning.Application.Features.TenantSetup.Commands;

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
            }).WithName("CreateTenantRequest").AllowAnonymous();

            // Feature 0002: the invitation email links to the provisioning UI, which posts the code here.
            // Anonymous: the tenant owner is not an Entra user. The code itself is the credential.
            app.MapPost("/public/acceptinvitation", async Task<Results<Ok<AcceptTenantInvitationResponse>, ProblemHttpResult>> (
                HttpContext httpContext,
                IMediator mediator,
                [FromBody] AcceptTenantInvitationRequest request,
                IValidator<AcceptTenantInvitationRequest> validator,
                CancellationToken cancellationToken) =>
            {
                var validationResult = await validator.ValidateAsync(request, cancellationToken);
                validationResult.ThrowIfInvalid();

                var result = await mediator.Send(new AcceptTenantInvitationCommand(request.Code.Trim()), cancellationToken);

                return result.Result switch
                {
                    InvitationAcceptanceResult.Accepted or InvitationAcceptanceResult.AlreadyAccepted =>
                        TypedResults.Ok(result.Adapt<AcceptTenantInvitationResponse>()),
                    InvitationAcceptanceResult.Expired => TypedResults.Problem(
                        statusCode: StatusCodes.Status410Gone,
                        title: "Invitation Expired",
                        detail: "The invitation has expired.",
                        instance: httpContext.Request.Path),
                    InvitationAcceptanceResult.Revoked => TypedResults.Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "Invitation Revoked",
                        detail: "The invitation has been revoked.",
                        instance: httpContext.Request.Path),
                    _ => throw new InvalidOperationException($"Unexpected invitation acceptance result {result.Result}."),
                };
            })
            .WithName("AcceptTenantInvitation")
            .Produces<AcceptTenantInvitationResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status410Gone)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .AllowAnonymous();

            app.MapPost("/public/tenantsetup", async (
                IMediator mediator, 
                [FromBody] TenantSetupRequest request, 
                IValidator<TenantSetupRequest> validator, 
                CancellationToken cancellationToken) =>
            {
                var validationResult = await validator.ValidateAsync(request, cancellationToken);
                validationResult.ThrowIfInvalid();

                var command = new TenantSetupCommand(request.Code.Trim(), request.OwnerName, request.TenantUsername, request.Password);
                var result = await mediator.Send(command);
                
                return TypedResults.Ok(result.Adapt<TenantSetupResponse>());

            }).WithName("TenantSetup")
            .Produces<TenantSetupResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .AllowAnonymous();

            // Feature 0006: the owner already has an account and proves it with its password.
            app.MapPost("/public/tenantsetup/existing-owner", async (
                IMediator mediator,
                [FromBody] ExistingOwnerTenantSetupRequest request,
                IValidator<ExistingOwnerTenantSetupRequest> validator,
                CancellationToken cancellationToken) =>
            {
                var validationResult = await validator.ValidateAsync(request, cancellationToken);
                validationResult.ThrowIfInvalid();

                var command = new ExistingOwnerTenantSetupCommand(request.Code.Trim(), request.Password);
                var result = await mediator.Send(command, cancellationToken);

                return TypedResults.Ok(result.Adapt<TenantSetupResponse>());

            }).WithName("ExistingOwnerTenantSetup")
            .Produces<TenantSetupResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting("AuthEndpoints") // It verifies a password.
            .AllowAnonymous();
        }
    }
}
