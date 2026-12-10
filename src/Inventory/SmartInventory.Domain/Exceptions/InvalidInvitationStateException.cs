namespace SmartInventory.Domain.Exceptions
{
    // Thrown when a tenant invitation is used in a state that does not allow the operation
    // (accepting an expired or revoked invitation, inviting twice, inviting a request that is not Invited).
    public class InvalidInvitationStateException : Exception
    {
        public Guid EntityId { get; }

        public InvalidInvitationStateException(Guid entityId, string message)
            : base(message)
        {
            EntityId = entityId;
        }
    }
}
