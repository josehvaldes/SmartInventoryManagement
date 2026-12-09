using Newtonsoft.Json;
using SmartInventory.Domain.Identity;
using SmartInventory.UnitTests.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.IntegrationTests.Data
{
    public static class TenantRequestsData
    {
        private static readonly string TenantRequestsFilePath = Path.Combine(AppContext.BaseDirectory, "Data", "tenant_requests.json");


        private static readonly JsonSerializerSettings _deserializationSettings = new()
        {
            ConstructorHandling = ConstructorHandling.AllowNonPublicDefaultConstructor,
            ContractResolver = new PrivateSetterContractResolver()
        };

        public static List<TenantRequest> GetTenantRequests()
        {

            if (string.IsNullOrWhiteSpace(TenantRequestsFilePath))
            {
                Console.WriteLine("File path is not provided. Skipping tenant requests loading.");
                throw new FileNotFoundException("File path is not provided. Skipping tenant requests loading.");
            }

            var json = File.ReadAllText(TenantRequestsFilePath);
            return JsonConvert.DeserializeObject<List<TenantRequest>>(json, _deserializationSettings) ?? new List<TenantRequest>();
        }
    }
}
