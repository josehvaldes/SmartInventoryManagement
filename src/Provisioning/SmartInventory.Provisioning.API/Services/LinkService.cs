using SmartInventory.Provisioning.Contracts;

namespace SmartInventory.Provisioning.API.Services
{
    public class LinkService(LinkGenerator linkGenerator, IHttpContextAccessor httpContextAccessor) : ILinkService
    {
        public IReadOnlyList<Link> GetTenantRequestLinks(Guid id)
        {
            var httpContext = httpContextAccessor.HttpContext
                ?? throw new InvalidOperationException("An HTTP request is required.");

            return
            [
                //new Link(
                //    linkGenerator.GetPathByName(httpContext, "GetTenantRequest", new { id }) ?? string.Empty,
                //    "self",
                //    "GET"),
                new Link(
                    linkGenerator.GetPathByName(httpContext, "CreateTenantRequest", new { }) ?? string.Empty,
                    "create-tenant-request",
                    "POST")
            ];
        }
    }
}
