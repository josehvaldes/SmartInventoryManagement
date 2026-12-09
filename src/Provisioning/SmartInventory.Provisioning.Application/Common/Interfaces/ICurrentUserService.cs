namespace SmartInventory.Provisioning.Application.Common.Interfaces
{
    /// <summary>
    /// The authenticated platform administrator (Microsoft Entra ID).
    /// </summary>
    public interface ICurrentUserService
    {
        /// <summary>Entra object id (<c>oid</c> claim); null when the request is not authenticated.</summary>
        string? UserId { get; }

        /// <summary>Display identity (<c>preferred_username</c>, falling back to <c>name</c>).</summary>
        string? UserName { get; }
    }
}
