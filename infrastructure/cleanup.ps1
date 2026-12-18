<#
.SYNOPSIS
    Deletes the runtime resources of the Provisioning platform and keeps the resource group.

.DESCRIPTION
    Deletes every resource of the types in $TypesToDelete from the resource group. Key Vault, the Static
    Web App, the managed identity and Log Analytics stay. Run main.bicep again to recreate what was deleted.

    Deleting the SQL server deletes its database and all its data.

.EXAMPLE
    ./infrastructure/cleanup.ps1 -ResourceGroup <name> -WhatIf    # only list what would be deleted
    ./infrastructure/cleanup.ps1 -ResourceGroup <name>            # ask before deleting
#>
[CmdletBinding(SupportsShouldProcess, ConfirmImpact = 'High')]
param(
    [Parameter(Mandatory)]
    [string]$ResourceGroup
)

$ErrorActionPreference = 'Stop'

# In deletion order: an environment can only be deleted once its apps and jobs are gone.
# The environment goes last because Azure takes 10 to 30 minutes to delete it.
$TypesToDelete = @(
    'Microsoft.App/jobs'
    'Microsoft.App/containerApps'
    'Microsoft.Sql/servers'              # also deletes its databases
    'Microsoft.App/managedEnvironments'
)

$subscription = az account show --query name --output tsv
if ($LASTEXITCODE -ne 0) { throw 'Not signed in to Azure. Run "az login" first.' }

# Collect everything first, so a failed query stops the script before anything is deleted.
$ids = @(foreach ($type in $TypesToDelete) {
    az resource list --resource-group $ResourceGroup --resource-type $type --query '[].id' --output tsv
    if ($LASTEXITCODE -ne 0) { throw "Could not list $type in '$ResourceGroup'." }
})

if ($ids.Count -eq 0) {
    Write-Host "Nothing to delete in '$ResourceGroup'."
    return
}

Write-Host "Subscription:   $subscription"
Write-Host "Resource group: $ResourceGroup"
Write-Host 'To delete:'
$ids | ForEach-Object { Write-Host "  $(($_ -split '/providers/')[-1])" }

if (-not $PSCmdlet.ShouldProcess("$($ids.Count) resources in '$ResourceGroup' ($subscription)", 'Delete permanently')) {
    return
}

foreach ($id in $ids) {
    $note = if ($id -like '*/managedEnvironments/*') { ' (usually 10 to 30 minutes)' } else { '' }
    Write-Host "Deleting $(($id -split '/providers/')[-1])$note ..."
    az resource delete --ids $id --output none
    if ($LASTEXITCODE -ne 0) { throw "Could not delete $id. Fix the cause and run the script again." }
}

Write-Host 'Done. Run main.bicep to recreate the deleted resources.'
