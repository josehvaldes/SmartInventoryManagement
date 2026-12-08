# run from root  .\scripts\builds\build-images.ps1
param(
    [string]$Version = "1.0"
)

$ErrorActionPreference = "Stop"

docker build -t "smartinventory-api:$Version" `
    -f .\src\Inventory\SmartInventory.API\Dockerfile `
    .\

docker build -t "smartinventory-provisioning-api:$Version" `
    -f .\src\Provisioning\SmartInventory.Provisioning.API\Dockerfile `
    .\

docker build -t "smartinventory-provisioning-worker:$Version" `
    -f .\src\Workers\SmartInventory.Provisioning.Worker\Dockerfile `
    .\