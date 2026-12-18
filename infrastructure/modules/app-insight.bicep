// 1. Log Analytics workspace: container logs. Kept by cleanup.ps1.

param location string
param name string

@description('Daily ingestion cap, in GB. A string because Bicep has no decimal type.')
param dailyCapGb string

resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: name
  location: location
  properties: {
    sku: {
      name: 'PerGB2018' // pay-as-you-go
    }
    retentionInDays: 30 // included in the ingestion price
    workspaceCapping: {
      dailyQuotaGb: json(dailyCapGb) // json() turns the string into a decimal number
    }
  }
}

output name string = logAnalytics.name
