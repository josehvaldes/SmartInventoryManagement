# Smart Inventory Management System

Multi-tenant inventory management portfolio project built with .NET 10, pragmatic Clean Architecture and CQRS-lite. It includes a tenant-scoped Inventory API and a separate tenant-provisioning API, worker and administration UI. It is a work in progress: see [Features](#features) for what works today and [Known issues](docs/KNOWN_ISSUES.md) for the known gaps and technical debt.

> Architecture and implementation decisions are recorded in [docs/adr](docs/adr).

## Architecture

- **Pragmatic Clean Architecture:** `Domain` → `Application` → `Infrastructure` → `API`. Handlers use an `IApplicationDbContext` abstraction instead of repositories.
- **Vertical slices:** each feature folder in `Application` holds its commands, queries, validators and DTOs.
- **CQRS-lite with MediatR:** pipeline behaviors for logging, validation and unit of work.
- **Domain model:** tenant-aware inventory entities and domain events. Integration events have an AWS SNS publisher in place, but it does not publish yet.
- **Two DbContexts:** Inventory (`SmartInventoryDbContext`) and Auth (`AuthDbContext`) on one SQL Server database.
- **Provisioning boundary:** a separate API and SPA for platform operations, plus a Hangfire worker. The Inventory API keeps its tenant-scoped authentication and authorization; provisioning uses Microsoft Entra ID.

Design decisions are recorded as ADRs in [docs/adr](docs/adr). More detail is in [docs/architecture](docs/architecture).

## Tech Stack

| Area | Technology |
|------|------------|
| Runtime | .NET 10, ASP.NET Core versioned controllers and minimal APIs (`Asp.Versioning`) |
| Frontend | React, TypeScript, Vite, Tailwind CSS, shadcn/ui, MSAL |
| Data | SQL Server, EF Core 10 (code-first migrations) |
| Cache | Microsoft Garnet / Redis (`StackExchange.Redis`) |
| Jobs | Hangfire with SQL Server storage (inventory and provisioning) |
| Application | MediatR 12.5, FluentValidation 12, Mapster |
| Cloud | AWS S3 (pre-signed uploads), Polly resilience policies |
| Security | Inventory JWT + refresh token cookie; Provisioning Microsoft Entra ID; rate limiting and CORS |
| Observability | Serilog, Prometheus, OpenTelemetry, Grafana, Loki, Tempo and health checks |
| API docs | OpenAPI, Scalar and a generated TypeScript provisioning client |
| Orchestration | .NET Aspire (SQL Server + Redis + API) |
| Testing | xUnit v3, FluentAssertions 7.2.2, NSubstitute, Testcontainers (SQL Server, Redis, LocalStack), Playwright |

## Features

| Area | Status |
|------|--------|
| Products: create, read, delete, paging, HATEOAS links, S3 image upload and pre-signed URLs | ✅ |
| Products: update | 🔲 domain only |
| Warehouses: create, read, delete, paging, address value object | ✅ |
| Warehouses: update | 🔲 pending |
| Stock: reduce stock | ✅ no concurrency control or transaction record yet |
| Stock: query by product | 🔲 query written, no endpoint |
| Auth: login, refresh token rotation, revoke token, rate-limited login and refresh | ✅ |
| Auth: Provisioning role-based authorization with Entra app roles (API and UI) | ✅ |
| Auth: Inventory role-based authorization | 🔲 tenant role policies exist but no endpoint uses them; any authenticated tenant member is allowed |
| Tenant isolation and tenant-scoped inventory access | ✅ |
| Provisioning: public tenant request, list requests, accept or reject them (API and UI) | ✅ |
| Provisioning: invite the tenant owner and accept the invitation (API, worker and UI) | ✅ emails are only logged, not sent |
| Provisioning: tenant setup by the owner: tenant, admin account and membership (API and UI) | ✅ only for owners without an existing account |
| Provisioning: create the tenant and its first membership after the invitation is accepted | 🔲 pending |
| Provisioning: membership management, resend or revoke invitations | 🔲 pending |
| Low-stock check job (Hangfire recurring job) | 🔲 scaffolded, logic pending |
| Integration events through AWS SNS | 🔲 scaffolded, nothing is published |
| Stock transactions and alerts | 🔲 domain only |
| Suppliers and purchase orders | 🔲 domain only |

Known defects and technical debt in these features are listed in [docs/KNOWN_ISSUES.md](docs/KNOWN_ISSUES.md).

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Node.js 24 and npm for the provisioning UI and Playwright tests.
- [Docker](https://docs.docker.com/get-docker/). It is required for the integration tests, and it is the easiest way to run SQL Server and Garnet locally.
- An AWS S3 bucket, only if you use the file-upload features.
- Microsoft Entra application registrations and configuration for live provisioning authentication.

### 1. Clone

```powershell
git clone https://github.com/josehvaldes/SmartInventoryManagement.git
cd SmartInventoryManagement
```

### 2. Start dependencies

**Option A: Aspire** starts SQL Server, Redis and the API together:

```powershell
dotnet run --project src/Inventory/SmartInventory.AspireAppHost
```

Aspire does not provide `ConnectionStrings:HangfireDb` or a valid JWT secret. Set them for the Inventory API as shown below before you start it.

**Option B: Docker Compose** starts SQL Server and Garnet and runs the API directly:

```powershell
# Create scripts/docker/.env containing MSSQL_SA_PASSWORD=<strong-password>
docker compose --env-file scripts/docker/.env -f scripts/docker/docker-compose-sqlserver.yml up -d
docker compose -f scripts/docker/docker-compose-garnet.yml up -d
```

Then configure the Inventory API using user secrets or environment variables and run:

```powershell
dotnet run --project src/Inventory/SmartInventory.API
```

```json
{
  "ConnectionStrings": {
    "SmartInventoryDb": "Server=localhost,1433;Database=SmartInventoryDB;User Id=sa;Password=<MSSQL_SA_PASSWORD>;TrustServerCertificate=True;",
    "HangfireDb": "Server=localhost,1433;Database=<existing database>;User Id=sa;Password=<MSSQL_SA_PASSWORD>;TrustServerCertificate=True;",
    "redis": "localhost:6379"
  },
  "JwtSettings": { "Secret": "<secret>", "Issuer": "<issuer>", "Audience": "<audience>" },
  "AwsSettings": { "AccessKey": "<key>", "SecretKey": "<secret>", "Region": "us-east-1", "S3BucketName": "<bucket>" }
}
```

`JwtSettings:Secret` must have at least 32 characters. The `HangfireDb` database must already exist: Hangfire creates its tables, not the database.

### 3. Migrations and seed data

The Inventory API applies both Auth and Inventory migrations on startup in `Development`. The Provisioning API applies Auth migrations in `Development`. Seeding is a separate, explicit step:

```powershell
$env:ConnectionStrings__SmartInventoryDb = "<connection string>"
Push-Location seeds/SmartInventory.Seeds
dotnet run                        # seed everything
dotnet run -- ProductSeeder       # or a single seeder
Pop-Location
```

Run the seeder from its project directory so its configuration files resolve correctly. The seeder applies both Auth and Inventory migrations before seeding; select only the seeders and data appropriate for your environment.

### 4. Explore

- API docs: `https://localhost:7134/scalar/v1` (ports are defined in `launchSettings.json`)
- Health: `/health`, `/health/ready` (SQL Server, Redis, memory, disk), `/health/live`
- Sample requests: [SmartInventory.API.http](src/Inventory/SmartInventory.API/SmartInventory.API.http)

Endpoints require an authenticated user by default; only endpoints explicitly marked `[AllowAnonymous]` or `.AllowAnonymous()` are public. Protected endpoints also require a valid tenant membership. Currently `/health` is public, while `/health/ready`, `/health/live`, `/metrics`, Scalar, and OpenAPI require authentication and tenant membership. Configure probes and monitoring accordingly, or explicitly mark an endpoint anonymous if public access is intended.

### 5. Provisioning services and UI

Configure the Provisioning API's `ConnectionStrings:SmartInventoryDb`, `ConnectionStrings:HangfireDb`, and `ConnectionStrings:Redis`, together with its `Authentication` section for Microsoft Entra ID. Use environment variables or user secrets for connection strings and other sensitive configuration. The worker needs `ConnectionStrings:SmartInventoryDb` and the same `ConnectionStrings:HangfireDb` as the API.

Run the services in separate terminals:

```powershell
dotnet run --project src/Provisioning/SmartInventory.Provisioning.API
dotnet run --project src/Workers/SmartInventory.Provisioning.Worker
```

The API's checked-in `Hangfire:UseInternalServer` setting is `false`, so the worker is needed for provisioning, notifications and default jobs. Setting it to `true` also starts a Hangfire server in the API; that server additionally consumes the cleanup queue. Ensure an active server handles every queue in use.

The UI loads runtime configuration from `src/provisioning-ui/public/config/app-config.json`, including the API address (without `/api`), Entra client and tenant IDs, API client ID and redirect URLs. Configure the registration and redirect URLs for your environment. `VITE_ENABLE_MOCKS=true` enables mock responses during development. Start the UI with:

```powershell
cd src/provisioning-ui
npm ci
npm run dev
```

The API defaults to `http://localhost:5174` and the UI to `http://localhost:5173` in their development configurations. The invitation email is not sent; the worker logs it, including the activation link.

The administration endpoints need an Entra **app role**. Define these roles on the **API's** app registration (not the UI's) with exactly these values, and assign them to the operators in the enterprise application:

| Role | Access |
|---|---|
| `PlatformAdmin` | Everything, including `/health` and `/healthz` |
| `PlatformOperator` | Hangfire dashboard; lists the tenant requests |
| `InvitationApprover` | Lists the tenant requests and accepts or rejects them |

Assign the roles before deploying: an operator without one only sees a "no access" message. A role change takes effect with the next access token (sign out and in again). `/metrics` is public, so restrict it at network level in a deployed environment.

## Docker Image

Build the Inventory API, Provisioning API and Provisioning Worker images from the repository root with [scripts/builds/build-images.ps1](scripts/builds/build-images.ps1):

```powershell
.\scripts\builds\build-images.ps1                  # tags all three images 1.0
.\scripts\builds\build-images.ps1 -Version 1.2.0   # tags all three images 1.2.0
```

Run the Inventory API image by passing configuration through environment variables:

```powershell
docker run --rm -p 8080:8080 `
  -e ConnectionStrings__SmartInventoryDb="<connection string>" `
  -e ConnectionStrings__HangfireDb="<connection string>" `
  -e ConnectionStrings__redis="<host>:6379" `
  -e JwtSettings__Secret="<secret>" -e JwtSettings__Issuer="<issuer>" -e JwtSettings__Audience="<audience>" `
  smartinventory-api:1.0
```

## Testing

```powershell
dotnet test SmartInventoryManagement.slnx          # Inventory unit and integration tests
dotnet test SmartInventory.Provisioning.slnx       # Provisioning unit and integration tests
dotnet build SmartInventory.Provisioning.Worker.slnx
```

Integration tests require Docker. They host the APIs in-process (`WebApplicationFactory`) and use Testcontainers for SQL Server and Redis; Inventory tests also use LocalStack for S3. Provisioning integration tests use test authentication and inspect Hangfire storage. See [ADR 0001](docs/adr/0001-testing-and-engineering-readiness.md).

For UI checks, install dependencies in both UI directories, then run:

```powershell
cd src/provisioning-ui
npm run generate:contracts
npm run lint
npm run build
cd ../../tests/provisioning-ui-tests
npm ci
npx playwright install chromium
npm run test:e2e
```

The Playwright configuration starts the UI with mocked API responses.

## CI/CD

GitHub Actions has separate workflows for [Inventory API](.github/workflows/ci-smart-inventory-api.yml), [Provisioning API](.github/workflows/ci-smart-provisioning-api.yml), and [Provisioning UI](.github/workflows/ci-provisioning-ui.yml). The API workflows use [build-dotnet.yml](.github/workflows/build-dotnet.yml); the UI workflow checks generated contracts, lint, build and Playwright tests. Workflows are path-filtered, and pushes to `main` publish the two API images to GitHub Container Registry. The worker is not built or published in CI yet. Inventory CI details: [docs/ci.md](docs/ci.md).

## Documentation

- [Architecture](docs/architecture/smart-inventory-architecture.md)
- [Domain model](docs/architecture/smart-inventory-domain.md)
- [Architecture decision records](docs/adr)
- [CI/CD](docs/ci.md)
- [Known issues and technical debt](docs/KNOWN_ISSUES.md)
- [Feature specs](docs/features)
- [Development log](docs/DEVLOG.md)

## Roadmap

- ✅ Domain model, EF Core schema, JWT auth
- ✅ First product, warehouse and stock endpoints, S3 uploads, Aspire
- ✅ Testing and engineering readiness ([ADR 0001](docs/adr/0001-testing-and-engineering-readiness.md))
- ✅ Tenant isolation and provisioning architecture foundation ([ADR 0006](docs/adr/0006-tenant-provisioning.md))
- ✅ Tenant requests and owner invitation ([feature 0001](docs/features/0001-accept-tenantrequests.md), [feature 0002](docs/features/0002-invite-tenant-owner.md))
- 🔲 Role-based authorization in both APIs
- 🔲 Complete tenant provisioning, membership management and administration UI
- 🔲 Stock transactions, purchase orders, alerts, full background jobs

## License

GPL-3.0. See [LICENSE](LICENSE).

## Author

Jose Valdes
