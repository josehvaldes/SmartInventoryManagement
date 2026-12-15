namespace SmartInventory.Provisioning.Contracts.Responses
{
    /// <summary>The signed-in operator, their provisioning roles and what the UI can offer them.</summary>
    public class WhoAmIResponse
    {
        public WhoAmIUser User { get; set; } = new();
        public string[] Roles { get; set; } = [];
        public string[] Capabilities { get; set; } = [];
    }

    public class WhoAmIUser
    {
        /// <summary>Entra ID object id.</summary>
        public string? Id { get; set; }
        public string? DisplayName { get; set; }

        /// <summary>Display only; never use it for authorization.</summary>
        public string? Email { get; set; }
    }
}
