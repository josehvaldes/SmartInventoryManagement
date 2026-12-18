// 4. Azure SQL server and database, and the connection string secret.
// Deleted by cleanup.ps1, with the data. The next deployment creates an empty database.

param location string
param serverName string
param databaseName string

@description('Login name of the SQL administrator. Cannot be changed once the server exists.')
param adminLogin string

@secure()
@minLength(16)
@description('Password of the SQL administrator. Must not contain ; or quotes, which would break the connection string.')
param adminPassword string

@description('Key Vault that receives the connection string.')
param keyVaultName string

resource sqlServer 'Microsoft.Sql/servers@2023-08-01' = {
  name: serverName
  location: location
  properties: {
    administratorLogin: adminLogin
    administratorLoginPassword: adminPassword
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled' // without a virtual network, the firewall rules below decide who can connect
  }
}

// 0.0.0.0 is a special value: it allows connections from inside Azure (any subscription, not only this one).
// The container apps need it because they have no fixed outbound address.
resource sqlAllowAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01' = {
  parent: sqlServer
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource sqlDatabase 'Microsoft.Sql/servers/databases@2023-08-01' = {
  parent: sqlServer
  name: databaseName
  location: location
  sku: {
    name: 'GP_S_Gen5' // General Purpose, serverless
    tier: 'GeneralPurpose'
    family: 'Gen5'
    capacity: 1 // maximum vCores
  }
  properties: {
    useFreeLimit: true
    freeLimitExhaustionBehavior: 'AutoPause' // pause until next month instead of charging
    minCapacity: json('0.5')
    autoPauseDelay: 60 // minutes without activity
    maxSizeBytes: 34359738368 // 32 GB, the free storage allowance
    requestedBackupStorageRedundancy: 'Local'
  }
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' existing = {
  name: keyVaultName
}

// Used for both ConnectionStrings__SmartInventoryDb and ConnectionStrings__HangfireDb.
// The 60-second timeout gives a paused database time to resume.
resource sqlConnectionString 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'sql-connection-string'
  properties: {
    value: 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Database=${sqlDatabase.name};User ID=${adminLogin};Password=${adminPassword};Encrypt=True;TrustServerCertificate=False;Connect Timeout=60;'
  }
}

output serverFqdn string = sqlServer.properties.fullyQualifiedDomainName
output databaseName string = sqlDatabase.name
