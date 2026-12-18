// 2. User-assigned managed identity. Kept by cleanup.ps1.

param location string
param name string

// The container apps run as this identity to read the Key Vault secrets.
resource appIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: name
  location: location
}

output id string = appIdentity.id
output name string = appIdentity.name
output principalId string = appIdentity.properties.principalId
