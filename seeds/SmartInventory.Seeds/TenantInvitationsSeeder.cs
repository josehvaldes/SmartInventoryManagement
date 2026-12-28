using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Infrastructure.Data.Context;
using SmartInventory.Seeds.CustomModel;
using System.Security.Cryptography;
using System.Text;
namespace SmartInventory.Seeds
{
    public class TenantInvitationsSeeder
    {
        private AuthDbContext _authContext;
        private PasswordHasher<TenantInvitation> _hasher;
        public TenantInvitationsSeeder(AuthDbContext context)
        {
            _authContext = context;
            _hasher = new PasswordHasher<TenantInvitation>();
        }

        public async Task Seed(string filePath) 
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                Console.WriteLine("File path is not provided or file does not exist. Skipping tenant invitation seeding.");
                return;
            }

            using (var reader = new StreamReader(filePath)) 
            {
                var json = await reader.ReadToEndAsync();
                var invitations = JsonConvert.DeserializeObject<List<TenantInvitation>>(json, SeederSettings.DeserializationSettings) ?? new List<TenantInvitation>();

                foreach (var invitation in invitations) 
                {
                    var exists = await _authContext.TenantInvitations.AnyAsync(t => t.Id == invitation.Id);
                    if (!exists)
                    {
                        var hash = HashCode(null!, invitation.InvitationCodeHash);
                        
                        typeof(TenantInvitation).GetProperty(nameof(TenantInvitation.InvitationCodeHash))!.SetValue(invitation, hash);

                        _authContext.TenantInvitations.Add(invitation);
                    }
                }
            }
            await _authContext.SaveChangesAsync();
        }

        private string HashCode(TenantInvitation invitation, string code)
        {
            byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(code));
            return Convert.ToHexString(hashBytes);
        }
    }
}
