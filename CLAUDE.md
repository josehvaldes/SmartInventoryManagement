# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project rules

- Don't add integration tests unless you are told to do so (from `AGENTS.MD`).
- Architecture decisions live in `docs/adr/` (template: `0000-template.md`). Read the relevant ADR before touching tenancy, auth, or provisioning code; a change that alters one of those decisions needs an ADR update or a new ADR.
- Feature work happens on `features/NNNN-<name>` branches, and commit messages are prefixed with the feature number (e.g. `0006 Fix ...`).

### Feature workflow

- Feature specs live in `docs/features/NNNN-<name>.md` (template: `0000-template.md`); `docs/features/roadmap.md` lists them in order. Read the feature doc before starting.
- Implement in the slices the doc defines (usually domain → API → UI), one commit per slice. Anything left under the doc's "Open questions" is a stop-and-ask, not a guess.
- Definition of done for every feature:
  - All three solutions build: `SmartInventory.Domain` is shared, so a Provisioning change can break `SmartInventoryManagement.slnx`.
  - `tests/SmartInventory.UnitTests` and `tests/SmartInventory.Provisioning.UnitTests` pass.
  - After a Provisioning endpoint or contract change: build the API, run `npm run generate:contracts`, and commit the OpenAPI JSON with the generated client.
  - In `src/provisioning-ui`: `npm run build` passes and `npm run lint` is run. Fix lint errors; list warnings for the user to review instead of fixing them. `src/generated/**` and `src/components/ui/**` (shadcn) are out of lint scope (already in the ESLint `globalIgnores`).
  - Playwright tests pass.

## Commands

There are three solution files (`.slnx`); pick the one that covers what you changed:

| Solution | Covers |
|---|---|
| `SmartInventoryManagement.slnx` | Inventory API + all its layers, seeds, `SmartInventory.UnitTests`, `SmartInventory.IntegrationTests` |
| `SmartInventory.Provisioning.slnx` | Provisioning API/Application/Infrastructure/Jobs, `SmartInventory.Provisioning.UnitTests`, `SmartInventory.Provisioning.IntegrationTests` |
| `SmartInventory.Provisioning.Worker.slnx` | Hangfire worker (build only, no tests) |

```powershell
dotnet build SmartInventoryManagement.slnx
dotnet test tests/SmartInventory.UnitTests                      # fast, no Docker
dotnet test tests/SmartInventory.Provisioning.UnitTests
dotnet test tests/SmartInventory.UnitTests --filter "FullyQualifiedName~CreateProductRequestValidator"   # single class/test
dotnet test SmartInventoryManagement.slnx                       # includes integration tests: Docker must be running
```

- Tests use xUnit v3 (VSTest runner, so `--filter` works), FluentAssertions (pinned at 7.2.2; v8+ is commercially licensed, so don't upgrade), and NSubstitute. Test methods are named `Should_<Outcome>_When_<Condition>`.
- Integration tests share `[Collection("Integration")]`, host the API in-process with `WebApplicationFactory`, and use Testcontainers (SQL Server, Redis, plus LocalStack for S3 in Inventory). Provisioning integration tests use test authentication and inspect Hangfire storage.
- CI (`.github/workflows/build-dotnet.yml`) runs `restore` → `build -c Release` → `test -c Release` per solution. Workflows are path-filtered.

Provisioning UI (`src/provisioning-ui`, React + Vite + TS):

```powershell
npm ci; npm run dev            # http://localhost:5173; VITE_ENABLE_MOCKS=true for mock responses
npm run generate:contracts     # regenerate src/generated/api from the API's OpenAPI JSON
npm run lint; npm run build
```

Playwright tests live in `tests/provisioning-ui-tests` (`npm ci`, `npx playwright install chromium`, `npm run test:e2e`); they start the UI with mocked API responses.

Testing pitfalls:

- **NSubstitute + `MockDbSetHelper`:** assign the mock `DbSet` to a variable before `.Returns(...)`. Creating a substitute inside another's `Returns` fails with `CouldNotSetReturnDueToNoLastCallException`.
- **MSW mocks** (`src/provisioning-ui/src/mocks/handlers.ts`): match URLs with `*/api/v1/...`. The `.env` and the Playwright config use different `VITE_API_BASE_URL` values, so absolute URLs only match one of them.
- **Playwright auth:** `e2e/auth/auth.setup.ts` seeds MSAL with a fake signed-in user; specs under `e2e/provisioning/` run as that user, so authenticated pages need no real login.

EF Core migrations (Inventory and Auth are separate contexts on the same database):

```powershell
dotnet ef migrations add <Name> --project src/Inventory/SmartInventory.Infrastructure --context SmartInventoryDbContext --output-dir Migrations/Inventory
dotnet ef migrations add <Name> --project src/Inventory/SmartInventory.Identity.Infrastructure --context AuthDbContext --output-dir Migrations/Auth
```

Design-time factories (`*DbContextFactory.cs`) use `FactorySettings` with a trusted connection. Migrations are applied on startup in `Development` (Inventory API: Auth + Inventory; Provisioning API: Auth). Seeding is explicit: run `dotnet run` (optionally `-- ProductSeeder`) from inside `seeds/SmartInventory.Seeds` with `ConnectionStrings__SmartInventoryDb` set.

## Architecture

Multi-tenant (.NET 10) system with two bounded services sharing one SQL Server database:

- **Inventory API** (`src/Inventory/`): tenant-scoped inventory, versioned controllers, own JWT + refresh-token-cookie auth.
- **Provisioning** (`src/Provisioning/` + `src/Workers/SmartInventory.Provisioning.Worker` + `src/provisioning-ui`): platform administration via minimal APIs, authenticated with Microsoft Entra ID (ADR 0006). It reuses `SmartInventory.Domain` and `SmartInventory.Identity.*` (where `AuthDbContext`, `Tenant`, and memberships live) rather than calling the Inventory API.
- `src/Common/SmartInventory.Common` is shared by both.

### Pragmatic Clean Architecture + vertical slices

`Domain` → `Application` → `Infrastructure` → `API`, with these deliberate choices:

- **No repositories or unit-of-work classes.** Handlers use `IApplicationDbContext` / `IAuthDbContext` directly. Don't introduce a repository layer.
- **CQRS-lite with MediatR:** each feature folder in `Application/Features/<Feature>/` holds `Commands/`, `Queries/`, and `DTO/`; each operation has its Command/Query, Handler, and Validator side by side, implementing `ICommand`/`IQuery` and `ICommandHandler`/`IQueryHandler`.
- **Pipeline behaviors** (`Application/Common/Behaviors`): Logging → Validation (FluentValidation, throws `ValidationException`) → UnitOfWork (calls `SaveChangesAsync` on the Inventory and Auth contexts). Handlers generally shouldn't save themselves.
- **Validation happens twice, on purpose:** API-layer validators validate the HTTP request models in `*.Contracts`, and Application-layer validators validate commands.
- **Mapping:** Mapster maps Contracts ↔ Application DTOs in the API layer. Both APIs register their rules in `Mappings/MappingConfig.cs`, called from `Program.cs`. Keep DTO property names matching the entity and contract so they map by convention; the Provisioning unit tests compile the whole Mapster configuration.
- **Status lifecycles live in the domain entity:** private setters, a table of allowed transitions, and one public `UpdateStatus` that dispatches to a private method per transition (see `TenantRequest`). Handlers hold no transition rules. Invalid transitions throw a domain exception that `GlobalExceptionHandler` maps to 409.
- **Errors:** `GlobalExceptionHandler` middleware in each API translates exceptions (`EntityNotFoundException`, `ValidationException`, `TenantException`, etc.) to HTTP responses.

### Tenancy (ADRs 0002–0005): the part most likely to bite

- Pool model: shared schema with a `TenantId` discriminator on entities implementing `ITenantEntity`.
- **Resolution:** pipeline order in `SmartInventory.API/Program.cs` is rate limiter → CORS → `UseAuthentication` → `UseAuthorization` → `TenantResolutionMiddleware` → `TenantContextMiddleware`, so tenant context is not available to authorization policies. `TenantResolutionMiddleware` runs on every request and is what serves unauthenticated calls (login, refresh): it reads the slug (subdomain first, request-header fallback), looks it up via `GetTenantBySlugQuery` (cached), and sets a resolved tenant id. `TenantContextMiddleware` skips anonymous endpoints; otherwise the JWT `tenantid`/`tenantrole` claims are the source of truth, validated on every request against an uncached `GetTenantMembershipsQuery` DB lookup. A slug that disagrees with the token's tenant is rejected (403); a request header must never override the token's tenant.
- **Isolation is enforced in `SmartInventoryDbContext`, not in handlers:** a global query filter on every `ITenantEntity` that fails closed (no tenant → no rows), and `SaveChangesAsync` overwrites `TenantId` on insert and rejects cross-tenant modify/delete. Don't add manual `Where(x => x.TenantId == ...)` filters. Treat any `IgnoreQueryFilters()`, `ExecuteUpdate`, or `ExecuteDelete` on tenant entities as a security-sensitive change.
- **Cache keys** must come from the injected `ICacheKeyFactory` (tenant-prefixed); there is no static key helper.
- **S3 keys** are `tenants/{tenantId}/...`; `IFileStorageService` is a singleton and receives `ITenantContext` per call.
- `IAuthDbContext` is intentionally not tenant-filtered.

### Provisioning flow and background jobs

- Creating a tenant request raises a domain event; `TenantRequestCreatedEventHandler` enqueues `IProvisionTenantRequestJob` through `IJobScheduler`, implemented with Hangfire in `Provisioning.Infrastructure`. Job implementations live in `Provisioning.Jobs`; queue names are in `JobQueues`.
- API and worker must share the same `ConnectionStrings:HangfireDb`. `Hangfire:UseInternalServer` is `false` by default, so the worker must be running for jobs to execute; only the API's internal server consumes the `cleanup` queue.
- Provisioning workflows are expected to be idempotent and retryable, and to record progress/failure state (ADR 0006).
- Inventory background jobs also use Hangfire (Quartz.NET was replaced, ADR 0006 §7). Unlike Provisioning, the Inventory API hosts its own Hangfire server (queues `inventory-jobs`, `notifications-jobs`, `default`); jobs live in `SmartInventory.Infrastructure/BackgroundJobs` and recurring schedules are registered in `HostedServices/HangfireJobRegistrationService`.

### Generated API contract (UI ↔ Provisioning API)

Building the Provisioning API writes `src/Provisioning/SmartInventory.Provisioning.API/openapi/SmartInventory.Provisioning.API.json` (`OpenApiGenerateDocumentsOnBuild`). The UI generates its TypeScript client from that file, and CI fails if `src/provisioning-ui/src/generated` is stale. After changing Provisioning endpoints or contracts: build the API, run `npm run generate:contracts`, and commit both the JSON and the generated client.

Provisioning endpoint conventions:

- Admin endpoints are minimal APIs under `/api/v1/...`.
- A simple status change is `PATCH /resources/{id}` with `{ "status": ... }`; more complex workflow steps use custom methods or a status sub-resource. The API validator limits which statuses each caller may set.
- Declare GET query parameters as plain lambda parameters with defaults, not `[AsParameters]` classes, so the generated client gets optional camelCase parameters.

### Auth defaults

Endpoints require authentication and a valid tenant membership unless marked `[AllowAnonymous]` / `.AllowAnonymous()`. Only `/health` is public. `/health/ready`, `/health/live`, `/metrics`, Scalar, and OpenAPI also require auth.

## Known gaps

- `GET /tenants` in the Provisioning API is a placeholder, and the platform-admin authorization policy from ADR 0006 is not yet implemented.
- `TenantRequestCreatedEventHandler` still enqueues `ProvisionTenantRequestJob` when a request is created, before any operator decision. It is kept as the reference example of domain events and will be cleaned up later (see `docs/features/0001-accept-tenantrequests.md`).
- `@tanstack/react-query` is installed but not wired up (no `QueryClientProvider`); the UI loads data with plain hooks.
