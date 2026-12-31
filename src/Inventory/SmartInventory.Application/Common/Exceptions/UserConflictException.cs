namespace SmartInventory.Application.Common.Exceptions
{
    /// <summary>An account with the same username or email already exists in the platform.</summary>
    public class UserConflictException(string property) : Exception($"A user with the same {property} already exists.")
    {
        /// <summary>What is taken, never its value: username or email.</summary>
        public string Property { get; } = property;
    }
}
