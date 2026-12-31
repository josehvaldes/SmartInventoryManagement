using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;

namespace SmartInventory.API.Conventions
{
    /// <summary>
    /// Declares an error response in the OpenAPI document. Use it on an action only for an error
    /// that <see cref="ErrorResponsesConvention"/> does not add.
    /// </summary>
    public class ProducesProblemAttribute(int statusCode, Type type)
        : ProducesResponseTypeAttribute(type, statusCode, MediaTypeNames.Application.ProblemJson)
    {
        public ProducesProblemAttribute(int statusCode) : this(statusCode, typeof(ProblemDetails))
        {
        }
    }
}
