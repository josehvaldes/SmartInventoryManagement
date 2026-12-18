// 8. Static Web App: hosts the Provisioning UI. Kept by cleanup.ps1, so its address never changes.
// This creates an empty site; the deploy job of .github/workflows/ci-provisioning-ui.yml uploads the UI.

@description('Region of the site\'s management data. The Free plan is only offered in a few regions; the files are served worldwide.')
param location string
param name string

resource staticWebApp 'Microsoft.Web/staticSites@2023-12-01' = {
  name: name
  location: location
  sku: {
    name: 'Free'
    tier: 'Free'
  }
  properties: {
    // No repository: the files are uploaded with a deployment token, not built by GitHub Actions.
    stagingEnvironmentPolicy: 'Disabled' // Free allows only a few preview environments, and there is no pull request flow
  }
}

output name string = staticWebApp.name
output hostName string = staticWebApp.properties.defaultHostname
