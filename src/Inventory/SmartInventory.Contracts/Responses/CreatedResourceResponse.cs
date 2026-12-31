namespace SmartInventory.Contracts.Responses
{
    public record CreatedResourceResponse(Guid Id, IReadOnlyList<Link> Links);
}