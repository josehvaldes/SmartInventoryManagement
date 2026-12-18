// 5. Container Apps environment, 6. the Garnet container app, 7. the Provisioning API container app
// and its database migration job.
// Deleted by cleanup.ps1.

param location string
param environmentName string
param garnetAppName string

@description('Log Analytics workspace that receives the container logs.')
param logAnalyticsName string

@description('Key Vault that holds the connection strings (and receives the Redis one).')
param keyVaultName string

param apiAppName string

@description('Full image name of the API, with its tag.')
param apiImage string

param migrationsJobName string

@description('Full image name of the migration bundle, with its tag.')
param migrationsImage string

@description('Resource ID of the identity the API runs as, to read the Key Vault secrets.')
param apiIdentityId string

@description('Host name of the Static Web App that serves the UI: the only origin the API accepts (CORS).')
param uiHostName string

@description('Microsoft Entra tenant of the API app registration.')
param entraTenantId string

@description('Client ID of the API app registration.')
param apiClientId string

resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2023-09-01' existing = {
  name: logAnalyticsName
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' existing = {
  name: keyVaultName
}

// ---------- 5. Container Apps environment ----------

resource containerEnv 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: environmentName
  location: location
  properties: {
    workloadProfiles: [
      {
        name: 'Consumption' // pay per use, no reserved machines
        workloadProfileType: 'Consumption'
      }
    ]
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logAnalytics.properties.customerId
        sharedKey: logAnalytics.listKeys().primarySharedKey // read here, so the key never leaves this module
      }
    }
  }
}

// ---------- 6. Container app: Garnet ----------

// Redis-compatible cache, reachable only from inside the environment. Its data is lost when it stops;
// the API then reads from the database.
resource garnetApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: garnetAppName
  location: location
  properties: {
    environmentId: containerEnv.id
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: false
        transport: 'tcp'
        targetPort: 6379
        exposedPort: 6379
      }
    }
    template: {
      containers: [
        {
          name: 'garnet'
          image: 'ghcr.io/microsoft/garnet:2.1.0'
          // The defaults (16 GB of data, 128 MB of index) do not fit in this container.
          args: [
            '--memory'
            '128m'
            '--index'
            '16m'
          ]
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
        }
      ]
      scale: {
        minReplicas: 0 // stops when nothing is connected, starts on the next connection
        maxReplicas: 1 // two replicas would be two separate caches
        rules: [
          {
            name: 'tcp-connections'
            tcp: {
              metadata: {
                concurrentConnections: '10'
              }
            }
          }
        ]
      }
    }
  }
}

// abortConnect=false lets the API start, and keep retrying, while Garnet is still starting.
resource redisConnectionString 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'redis-connection-string'
  properties: {
    value: '${garnetApp.name}:6379,abortConnect=false'
  }
}

// ---------- 7. Container app: Provisioning API ----------

// Public HTTPS. Also runs the Hangfire jobs, since the worker is not deployed.
resource apiApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: apiAppName
  location: location
  // The secrets below are read by URL, which Bicep does not see as a dependency: wait for the Redis one
  // (the SQL one comes from sql-server.bicep, which main.bicep deploys first).
  dependsOn: [
    redisConnectionString
  ]
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${apiIdentityId}': {}
    }
  }
  properties: {
    environmentId: containerEnv.id
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false // http:// requests are redirected to https://
      }
      // Key Vault references: the app reads the values at startup, as the identity above.
      secrets: [
        {
          name: 'sql-connection-string'
          keyVaultUrl: '${keyVault.properties.vaultUri}secrets/sql-connection-string'
          identity: apiIdentityId
        }
        {
          name: 'redis-connection-string'
          keyVaultUrl: '${keyVault.properties.vaultUri}secrets/redis-connection-string'
          identity: apiIdentityId
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: apiImage
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          // Settings that differ from appsettings.json. "__" stands for ":" in a setting name.
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ConnectionStrings__SmartInventoryDb', secretRef: 'sql-connection-string' }
            { name: 'ConnectionStrings__HangfireDb', secretRef: 'sql-connection-string' }
            { name: 'ConnectionStrings__Redis', secretRef: 'redis-connection-string' }
            { name: 'Authentication__TenantId', value: entraTenantId }
            { name: 'Authentication__ClientId', value: apiClientId }
            { name: 'Cors__AllowedOrigins__0', value: 'https://${uiHostName}' }
            { name: 'TenantInvitation__RedirectUrl', value: 'https://${uiHostName}' }
            { name: 'Hangfire__UseInternalServer', value: 'true' }
          ]
          // "/" is the only anonymous endpoint that says the app is up; /health requires a role.
          probes: [
            {
              type: 'Startup'
              httpGet: { path: '/', port: 8080 }
              periodSeconds: 5
              failureThreshold: 24 // up to 2 minutes to start, while a paused database resumes
            }
            {
              type: 'Liveness'
              httpGet: { path: '/', port: 8080 }
              periodSeconds: 30
            }
          ]
        }
      ]
      scale: {
        minReplicas: 0 // stops after a few idle minutes; the next request starts it (slow first request)
        maxReplicas: 1 // the internal Hangfire server and the cache assume one instance
        rules: [
          {
            name: 'http-requests'
            http: {
              metadata: {
                concurrentRequests: '50'
              }
            }
          }
        ]
      }
    }
  }
}

// ---------- 7b. Container Apps job: database migrations ----------

// Applies the EF Core migrations (AuthDbContext). Started by hand after each deployment:
//   az containerapp job start --name <name> --resource-group <group>
resource migrationsJob 'Microsoft.App/jobs@2024-03-01' = {
  name: migrationsJobName
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${apiIdentityId}': {}
    }
  }
  properties: {
    environmentId: containerEnv.id
    workloadProfileName: 'Consumption'
    configuration: {
      triggerType: 'Manual'
      manualTriggerConfig: {
        parallelism: 1
        replicaCompletionCount: 1
      }
      replicaTimeout: 600 // seconds; includes resuming a paused database
      replicaRetryLimit: 1
      secrets: [
        {
          name: 'sql-connection-string'
          keyVaultUrl: '${keyVault.properties.vaultUri}secrets/sql-connection-string'
          identity: apiIdentityId
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'migrations'
          image: migrationsImage
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            { name: 'ConnectionStrings__SmartInventoryDb', secretRef: 'sql-connection-string' }
          ]
        }
      ]
    }
  }
}

output environmentName string = containerEnv.name
output garnetAppName string = garnetApp.name
output apiAppName string = apiApp.name
output apiUrl string = 'https://${apiApp.properties.configuration.ingress.fqdn}'
output migrationsJobName string = migrationsJob.name
