using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
//using SmartInventory.Application.Common.Tenants;
using SmartInventory.Domain.Exceptions;
using SmartInventory.Provisioning.Application.Common.Exceptions;

namespace SmartInventory.Provisioning.API.Middleware
{
    public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
        : IExceptionHandler
    {
        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            var (statusCode, title) = exception switch
            {
                EntityNotFoundException => (StatusCodes.Status404NotFound, "Not Found"),
                ValidationException => (StatusCodes.Status422UnprocessableEntity, "Validation Error"),
                UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Unauthorized"),
                InvalidStatusTransitionException => (StatusCodes.Status409Conflict, "Invalid Status Transition"),
                InvalidInvitationStateException => (StatusCodes.Status409Conflict, "Invalid Invitation State"),
                TenantSetupConflictException => (StatusCodes.Status409Conflict, "Tenant Setup Conflict"),
                _ => (StatusCodes.Status500InternalServerError, "Server Error")
            };

            var detail = exception.Message;


            if (statusCode >= 500)
            {
                logger.LogError(
                exception,
                "Exception: {Type} | Status: {StatusCode} | Message: {Message}",
                exception.GetType().Name,
                statusCode,
                exception.Message);
            }
            else
            {
                logger.LogWarning(
                exception,
                "Exception: {Type} | Status: {StatusCode} | Message: {Message}",
                exception.GetType().Name,
                statusCode,
                exception.Message);
            }

            ProblemDetails problemDetails = exception switch
            {
                ValidationException validationException => new ValidationProblemDetails(validationException.Errors)
                {
                    Status = statusCode,
                    Title = title,
                    Detail = detail,
                    Instance = httpContext.Request.Path
                },
                // The UI shows the error next to the field, so it needs the name as data.
                TenantSetupConflictException conflictException => new ProblemDetails
                {
                    Status = statusCode,
                    Title = title,
                    Detail = detail,
                    Instance = httpContext.Request.Path,
                    Extensions = { ["field"] = conflictException.Property }
                },
                _ => new ProblemDetails
                {
                    Status = statusCode,
                    Title = title,
                    Detail = detail,
                    Instance = httpContext.Request.Path
                }
            };

            httpContext.Response.StatusCode = statusCode;

            await httpContext.Response.WriteAsJsonAsync(problemDetails, problemDetails.GetType(), cancellationToken);

            return true; // true = exception is handled, do not propagate further
        }
    }
}
