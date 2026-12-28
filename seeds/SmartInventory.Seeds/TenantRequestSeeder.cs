using Newtonsoft.Json;
using SmartInventory.Domain.Identity;
using SmartInventory.Identity.Infrastructure.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace SmartInventory.Seeds
{
    public class TenantRequestSeeder
    {

        private AuthDbContext _authContext;
        public TenantRequestSeeder(AuthDbContext context)
        {
            _authContext = context;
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
                var tenantRequests = JsonConvert.DeserializeObject<List<TenantRequest>>(json, SeederSettings.DeserializationSettings) ?? new List<TenantRequest>();

                foreach (var tenantRequest in tenantRequests)
                {
                    var exists = await _authContext.TenantRequests.AnyAsync(t => t.Id == tenantRequest.Id);
                    if (!exists)
                    {
                        _authContext.TenantRequests.Add(tenantRequest);
                    }
                }
                await _authContext.SaveChangesAsync();
            }
        }

    }
}
