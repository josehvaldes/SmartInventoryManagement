namespace SmartInventory.Contracts.Responses
{
    public record ApiVersionResponse(string Version, bool IsDeprecated, string? SunsetPolicy);
}