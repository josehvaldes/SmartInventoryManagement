namespace SmartInventory.Contracts.Requests.Users
{
    public class RegisterTenantUserRequest
    {
        public string Name { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;

        /// <summary>Manager or Member.</summary>
        public string Role { get; set; } = string.Empty;
    }
}
