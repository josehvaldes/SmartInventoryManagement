using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartInventory.Contracts.Responses;

namespace SmartInventory.API.Controllers
{
    [ApiController]
    [Route("api/versions")]
    [ApiVersionNeutral]
    public class VersionsController(IApiVersionDescriptionProvider provider) : ControllerBase
    {
        [HttpGet]
        [AllowAnonymous]
        [ProducesResponseType(typeof(IEnumerable<ApiVersionResponse>), StatusCodes.Status200OK)]
        public IActionResult Get()
        {
            var versions = provider.ApiVersionDescriptions
                .OrderBy(v => v.ApiVersion)
                .Select(v => new ApiVersionResponse(
                    v.GroupName,
                    v.IsDeprecated,
                    v.SunsetPolicy?.Date?.ToString("yyyy-MM-dd")));

            return Ok(versions);
        }
    }
}
