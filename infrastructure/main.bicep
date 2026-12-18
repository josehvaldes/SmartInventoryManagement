// Provisioning platform (docs/features/0004-deployment-in-azure.md).
// Deployed to an existing resource group; it can be run again at any time.
// Each module in ./modules holds one part of the platform; this file names the resources and connects them.
targetScope = 'resourceGroup'

// ---------- Parameters ----------

@description('Azure region of every resource. Defaults to the region of the resource group.')
param location string = resourceGroup().location

@description('Region of the Static Web App. Its Free plan is only offered in westus2, centralus, eastus2, westeurope and eastasia.')
param staticWebAppLocation string = 'centralus'

@description('Workload name, the middle part of every resource name: <type>-<workload>-<instance>.')
param workload string

@description('Instance number, the suffix of every resource name.')
@minLength(2)
@maxLength(2)
param instance string

@description('Daily ingestion cap of Log Analytics, in GB. A string because Bicep has no decimal type.')
param logDailyCapGb string

@description('Login name of the SQL administrator.')
param sqlAdminLogin string

@secure()
@minLength(16)
@description('Password of the SQL administrator. Must not contain ; or quotes, which would break the connection string.')
param sqlAdminPassword string

@description('Image of the Provisioning API, without its tag.')
param apiImageName string

@description('Image of the migration bundle, without its tag.')
param migrationsImageName string

@description('Tag of the API and migration images, built from the same commit. Use a sha-<commit> tag: re-deploying the same tag does not pull a newer image.')
param imageTag string

@description('Microsoft Entra tenant of the app registrations.')
param entraTenantId string

@description('Client ID of the Provisioning API app registration.')
param apiClientId string

// ---------- Names ----------

var nameSuffix = '${workload}-${instance}'

// ---------- Modules ----------
// The module name is the name of its deployment under Settings > Deployments in the portal.

module logs 'modules/app-insight.bicep' = {
  name: 'log-analytics'
  params: {
    location: location
    name: 'log-${nameSuffix}'
    dailyCapGb: logDailyCapGb
  }
}

module identities 'modules/identities.bicep' = {
  name: 'identities'
  params: {
    location: location
    name: 'id-${nameSuffix}'
  }
}

module vault 'modules/key-vault.bicep' = {
  name: 'key-vault'
  params: {
    location: location
    name: 'kv-${nameSuffix}'
    readerIdentityId: identities.outputs.id
    readerPrincipalId: identities.outputs.principalId
  }
}

module sql 'modules/sql-server.bicep' = {
  name: 'sql-server'
  params: {
    location: location
    serverName: 'sql-${nameSuffix}'
    databaseName: 'sqldb-${nameSuffix}'
    adminLogin: sqlAdminLogin
    adminPassword: sqlAdminPassword
    keyVaultName: vault.outputs.name // also makes this module wait for the vault
  }
}

module ui 'modules/static-web-app.bicep' = {
  name: 'static-web-app'
  params: {
    location: staticWebAppLocation
    name: 'stapp-${nameSuffix}'
  }
}

module containerApps 'modules/container-apps.bicep' = {
  name: 'container-apps'
  // The API and the migration job read sql-connection-string, which the sql module writes.
  dependsOn: [
    sql
  ]
  params: {
    location: location
    environmentName: 'cae-${nameSuffix}'
    garnetAppName: 'ca-${workload}-garnet-${instance}'
    logAnalyticsName: logs.outputs.name // also makes this module wait for the workspace
    keyVaultName: vault.outputs.name // also waits for the vault, and for the identity's role on it
    apiAppName: 'ca-${workload}-api-${instance}'
    apiImage: '${apiImageName}:${imageTag}'
    migrationsJobName: 'caj-${workload}-migrations-${instance}'
    migrationsImage: '${migrationsImageName}:${imageTag}'
    apiIdentityId: identities.outputs.id
    uiHostName: ui.outputs.hostName
    entraTenantId: entraTenantId
    apiClientId: apiClientId
  }
}

// ---------- Outputs ----------

output logAnalyticsName string = logs.outputs.name
output appIdentityName string = identities.outputs.name
output keyVaultName string = vault.outputs.name
output sqlServerFqdn string = sql.outputs.serverFqdn
output sqlDatabaseName string = sql.outputs.databaseName
output containerEnvName string = containerApps.outputs.environmentName
output garnetAppName string = containerApps.outputs.garnetAppName
output staticWebAppName string = ui.outputs.name
output staticWebAppHostName string = ui.outputs.hostName
output apiAppName string = containerApps.outputs.apiAppName
output apiUrl string = containerApps.outputs.apiUrl
output migrationsJobName string = containerApps.outputs.migrationsJobName
