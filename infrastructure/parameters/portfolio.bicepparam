using '../main.bicep'

param workload = 'smartinventory'
param instance = '01'

// About 5 GB a month, the free ingestion allowance of Log Analytics.
param logDailyCapGb = '0.16'

param sqlAdminLogin = 'smartinventoryadmin'

// Never write the password here: set the variable in the terminal before deploying.
param sqlAdminPassword = readEnvironmentVariable('SQL_ADMIN_PASSWORD')

// Provisioning API and its migration bundle. Public images, built by .github/workflows/ci-smart-provisioning-api.yml.
param apiImageName = 'ghcr.io/josehvaldes/smartprovisioning-api'
param migrationsImageName = 'ghcr.io/josehvaldes/smartprovisioning-migrations'
// Set IMAGE_TAG=sha-<commit> to deploy a specific build; 'latest' is only read when the app is created.
param imageTag = readEnvironmentVariable('IMAGE_TAG', 'latest')

// Microsoft Entra ID (outside the resource group): the same values as scripts/docker/provisioning.env.
param entraTenantId = '5bdb18df-67db-40e0-a1df-145af0bbef1d'
param apiClientId = '6c8e47e6-54ce-4ead-9184-7348afbb1d36'
