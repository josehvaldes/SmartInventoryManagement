using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SmartInventory.Domain.Identity;
using SmartInventory.Provisioning.Application.Common.Security;
using SmartInventory.UnitTests.Common;

namespace SmartInventory.Provisioning.IntegrationTests.Data
{
    public static class TenantInvitationsData
    {
        private static readonly string TenantInvitationsFilePath = Path.Combine(AppContext.BaseDirectory, "Data", "tenant_invitations.json");

        private static readonly JsonSerializerSettings _deserializationSettings = new()
        {
            ConstructorHandling = ConstructorHandling.AllowNonPublicDefaultConstructor,
            ContractResolver = new PrivateSetterContractResolver()
        };

        public static List<TenantInvitation> GetTenantInvitations()
        {
            if (string.IsNullOrWhiteSpace(TenantInvitationsFilePath))
            {
                Console.WriteLine("File path is not provided. Skipping tenant invitations loading.");
                throw new FileNotFoundException("File path is not provided. Skipping tenant invitations loading.");
            }
            var json = File.ReadAllText(TenantInvitationsFilePath);
            var invitations = JArray.Parse(json);
            foreach (var invitation in invitations)
            {
                var id = invitation["id"]?.ToObject<Guid>()
                    ?? throw new JsonSerializationException("A tenant invitation is missing its id.");
                invitation["invitationCodeHash"] = Hash.ComputeSha256Hash(id.ToString("N"));
            }

            return invitations.ToObject<List<TenantInvitation>>(JsonSerializer.Create(_deserializationSettings))
                ?? throw new JsonSerializationException("Tenant invitations could not be deserialized.");
        }
    }
}
