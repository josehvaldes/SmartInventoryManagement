namespace SmartInventory.Domain.Identity
{
    /// <summary>
    /// The administrator who accepts or rejects a tenant request.
    /// </summary>
    /// <param name="Id">Identity provider object id (Entra <c>oid</c> claim).</param>
    /// <param name="Name">Display identity (Entra <c>preferred_username</c> or <c>name</c> claim).</param>
    public sealed record TenantRequestDecider(string Id, string Name);
}
