<#
.SYNOPSIS
    Builds the Provisioning UI and uploads it to the Static Web App.

.DESCRIPTION
    Run it after main.bicep has created the Static Web App, and again after every UI change.
    It builds src/provisioning-ui, writes the deployed config/app-config.json (the API address and the
    sign-in redirect addresses of this site; the Entra IDs are copied from public/config/app-config.json),
    then uploads dist with the site's deployment token. The token is never printed or saved.

.EXAMPLE
    ./infrastructure/publish-ui.ps1 -ResourceGroup rg-smartinventory-test-01 -ApiBaseUrl https://<api host> -WhatIf   # build only
    ./infrastructure/publish-ui.ps1 -ResourceGroup rg-smartinventory-test-01 -ApiBaseUrl https://<api host>
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)]
    [string]$ResourceGroup,

    [string]$StaticWebAppName = 'stapp-smartinventory-01',

    # Address of the Provisioning API, without a trailing slash. Omit it until the API is deployed.
    [string]$ApiBaseUrl
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true   # a failing az or npm stops the script
$SwaCliVersion = '2.1.0'
$uiFolder = Join-Path $PSScriptRoot '..' 'src' 'provisioning-ui' -Resolve

$hostName = az staticwebapp show --name $StaticWebAppName --resource-group $ResourceGroup --query defaultHostname --output tsv
$siteUrl = "https://$hostName"
Write-Host "Site: $siteUrl"

Push-Location $uiFolder
try {
    npm ci
    npm run build

    $config = Get-Content 'public/config/app-config.json' -Raw | ConvertFrom-Json
    if ($ApiBaseUrl) {
        $config.api.baseUrl = $ApiBaseUrl.TrimEnd('/')
    }
    else {
        Write-Warning "No -ApiBaseUrl: the site keeps calling $($config.api.baseUrl)."
    }
    $config.redirectUri = "$siteUrl/redirect.html"
    $config.postLogoutRedirectUri = "$siteUrl/redirect.html"
    $config | ConvertTo-Json -Depth 5 | Set-Content 'dist/config/app-config.json' -Encoding utf8NoBOM -WhatIf:$false   # build output, written even with -WhatIf
    Write-Host 'Deployed config/app-config.json:'
    Get-Content 'dist/config/app-config.json' | Write-Host

    if (-not $PSCmdlet.ShouldProcess($siteUrl, 'Upload dist')) {
        return
    }

    $env:SWA_CLI_DEPLOYMENT_TOKEN = az staticwebapp secrets list --name $StaticWebAppName --resource-group $ResourceGroup --query properties.apiKey --output tsv
    npx --yes "@azure/static-web-apps-cli@$SwaCliVersion" deploy dist --env production
    Write-Host "Done: $siteUrl"
}
finally {
    Remove-Item Env:SWA_CLI_DEPLOYMENT_TOKEN -ErrorAction SilentlyContinue
    Pop-Location
}
