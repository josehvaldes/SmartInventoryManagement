# Feature 0004 deployment of Provisioning platform in Azure

## Status: 
Proposed 

## Date: 2026-12-17

## Context
We need to deploy the provisioning platform in Azure using infrastructure as code with bicep.

## Decision
Deploy only the Provisioning platform. The Inventory API is out of scope for now, to save costs.

All Azure resources live in one resource group. It stays for as long as the project does: deleting it means the project is over.

- `infrastructure/main.bicep` creates or updates the resources. It can be run again at any time.
- `infrastructure/cleanup.ps1` deletes the resources that can cost money while they are not used. Running `main.bicep` again recreates them.

### Services
| # | Service | Plan | Purpose | Deleted by cleanup |
|---|---|---|---|---|
| 1 | Log Analytics workspace | Pay-as-you-go, with a daily cap | Container logs | No |
| 2 | User-assigned managed identity | Free | Lets the container apps read Key Vault secrets | No |
| 3 | Key Vault | Standard, billed per operation | SQL and Redis connection strings | No |
| 4 | Azure SQL logical server and 1 database | Free offer (serverless, pauses when the free limit is reached) | `SmartInventoryDb` and `HangfireDb` both point to this database | Yes, with its data |
| 5 | Container Apps environment | Consumption | Hosts the container apps | Yes |
| 6 | Container app: Garnet | Consumption, internal TCP ingress | Redis-compatible cache, image `ghcr.io/microsoft/garnet` | Yes |
| 7 | Container app: Provisioning API | Consumption, public HTTPS ingress, 0 to 1 replicas | The API, which also runs the Hangfire jobs (`Hangfire__UseInternalServer=true`) | Yes |
| 8 | Static Web App | Free | Provisioning UI | No, so its address never changes |

The container images are public in GitHub Container Registry (`ghcr.io`), so no Azure Container Registry is needed.

### Not deployed
- Provisioning worker: the API's internal Hangfire server processes the same queues. While the API is scaled to zero, scheduled and retried jobs wait for the next request.
- AWS keys: only the Inventory API uses S3.
- OpenTelemetry collector, Prometheus and Grafana: container logs are enough for now.

### Outside the resource group
These survive when the resource group is deleted, and `main.bicep` does not create them:
- Microsoft Entra ID app registrations (API and UI) and their app roles.
- Container images in `ghcr.io`.

## Tests
Run the `infrastructure/main.bicep` script and check the resources needed to run the provisioning platform are created.

## Definition of done


## Open questions
1. **Database migrations.** The API applies them only in `Development`. Proposed: an EF Core migration bundle in its own image, run once per deployment as a manually started Container Apps job.
2. **API address.** After a cleanup, the API gets a new host name, so `api.baseUrl` in the deployed `config/app-config.json` must be updated. Which deployment step does it?

## Related ADRS or Features
