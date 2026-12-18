// 3. Key Vault and the identity's permission to read its secrets. Kept by cleanup.ps1.
// The secrets themselves are written by the modules that know their values.

param location string
param name string

@description('Resource ID of the identity that reads the secrets. Part of the role assignment name.')
param readerIdentityId string

@description('Principal ID of that identity.')
param readerPrincipalId string

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: name
  location: location
  properties: {
    tenantId: subscription().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true // access is granted with Azure roles, not access policies
    enableSoftDelete: true
    softDeleteRetentionInDays: 30 // cannot be changed once the vault exists
    // The container apps have no virtual network, so they reach the vault through its public endpoint.
    // Reading a secret still needs a Microsoft Entra sign-in and a role on the vault.
    publicNetworkAccess: 'Enabled'
    networkAcls: {
      defaultAction: 'Allow'
      bypass: 'None'
    }
  }
}

// Built-in role "Key Vault Secrets User": read secret values, nothing else.
resource secretsUserRole 'Microsoft.Authorization/roleDefinitions@2022-04-01' existing = {
  scope: subscription()
  name: '4633458b-17de-408a-b874-0445c86b69e6'
}

resource readerSecretsUser 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: keyVault
  name: guid(keyVault.id, readerIdentityId, secretsUserRole.id) // same name on every run, so no duplicates
  properties: {
    roleDefinitionId: secretsUserRole.id
    principalId: readerPrincipalId
    principalType: 'ServicePrincipal' // avoids a failure when the identity was created seconds ago
  }
}

output name string = keyVault.name
