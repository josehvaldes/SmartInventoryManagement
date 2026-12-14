namespace SmartInventory.Provisioning.Application.Common.Interfaces
{
    // Marks a request that carries a secret (a code, a token): LoggingBehavior logs its name, never its content.
    public interface ISensitiveRequest
    {
    }
}
