using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace SmartInventory.API.Conventions
{
    /// <summary>
    /// Declares in the OpenAPI document the errors that follow from the shape of an action, so that no action
    /// has to repeat them. It does not change what the API returns.
    /// </summary>
    public class ErrorResponsesConvention : IActionModelConvention
    {
        // TenantResolutionMiddleware can answer 400, 403 and 404 to any request that has a slug, also an anonymous one.
        private static readonly int[] CommonStatusCodes =
        [
            StatusCodes.Status403Forbidden,
            StatusCodes.Status404NotFound,
            StatusCodes.Status429TooManyRequests,
            StatusCodes.Status500InternalServerError
        ];

        public void Apply(ActionModel action)
        {
            foreach (var statusCode in CommonStatusCodes)
                action.Filters.Add(new ProducesProblemAttribute(statusCode));

            if (!action.Attributes.OfType<IAllowAnonymous>().Any())
                action.Filters.Add(new ProducesProblemAttribute(StatusCodes.Status401Unauthorized));

            // An id in the route is not validated: the route constraint rejects a value that is not a Guid.
            if (action.Parameters.Any(parameter => parameter.ParameterType != typeof(Guid)))
            {
                action.Filters.Add(new ProducesProblemAttribute(StatusCodes.Status400BadRequest, typeof(ValidationProblemDetails)));
                action.Filters.Add(new ProducesProblemAttribute(StatusCodes.Status422UnprocessableEntity, typeof(ValidationProblemDetails)));
            }
            else
            {
                action.Filters.Add(new ProducesProblemAttribute(StatusCodes.Status400BadRequest));
            }
        }
    }
}
