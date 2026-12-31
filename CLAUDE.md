# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project rules

- Don't add integration tests unless you are told to do so (from `AGENTS.MD`).
- Architecture decisions live in `docs/adr/` (template: `0000-template.md`). Read the relevant ADR before touching tenancy, auth, or provisioning code; a change that alters one of those decisions needs an ADR update or a new ADR.
- Feature work happens on `features/NNNN-<name>` branches, and commit messages are prefixed with the feature number (e.g. `0006 Fix ...`).
- Fixes a feature needs but that are not part of it (a vulnerable package, test infrastructure) go in their own commit on the feature branch, still prefixed with the feature number.
- Before committing changes you did not write, read their diff; leftover debugging code is a stop-and-ask.

### Feature workflow

- Feature specs live in `docs/features/NNNN-<name>.md` (template: `0000-template.md`); `docs/features/roadmap.md` lists them in order. Edit a feature doc only when told to.
- The procedure (read the spec, branch, slices, verify, report) is the `/feature NNNN` skill in `.claude/skills/feature/`. Slices are committed one by one without approval stops; the developer then reviews, writes the integration tests and asks for the PR.
- Unit tests are mandatory with every slice. Existing integration tests must keep passing, but new ones are the developer's (see "Don't add integration tests" above).
- Definition of done for every feature (`./scripts/verify.ps1` checks all of it, see Commands; run it with `-Changed` before each slice's commit and in full after the last slice and before opening a PR; it must end with `All steps that ran passed.`, or `Nothing to verify` for a documentation-only change):
  - All three solutions build: `SmartInventory.Domain` is shared, so a Provisioning change can break `SmartInventoryManagement.slnx`.
  - `tests/SmartInventory.UnitTests` and `tests/SmartInventory.Provisioning.UnitTests` pass.
  - The existing integration tests (`SmartInventory.IntegrationTests`, `SmartInventory.Provisioning.IntegrationTests`) pass; they need Docker.
  - After a Provisioning endpoint or contract change: build the API, run `npm run generate:contracts`, and commit the OpenAPI JSON with the generated client.
  - In `src/provisioning-ui`: `npm run build` passes and `npm run lint` is run. Fix lint errors; list warnings for the user to review instead of fixing them. `src/generated/**` and `src/components/ui/**` (shadcn) are out of lint scope (already in the ESLint `globalIgnores`).
  - Playwright tests pass.

## Commands

Verify everything (the definition of done) with one script. It builds the three solutions, runs unit and integration tests, checks that the generated UI client matches the OpenAPI JSON, then runs UI lint, UI build and Playwright. It prints a summary table and exits 1 if a step fails.

```powershell
./scripts/verify.ps1                                # everything: needs Docker and the Playwright browser
./scripts/verify.ps1 -Changed                       # only what the files that differ from main affect (each slice)
./scripts/verify.ps1 -SkipIntegration -SkipE2E      # quick loop while working (no Docker)
./scripts/verify.ps1 -Configuration Release -FailFast   # same configuration as CI, stop at the first failure
```

It fails a test step that runs zero tests (a project without `Microsoft.NET.Test.Sdk` is skipped silently by `dotnet test`), and reverts files whose only change is line endings (the OpenAPI JSON after a build, the generated client after `generate:contracts`). Lint warnings are reported, not failed.

`-Changed` maps folders to steps with `$ScopeRules` in the script: shared projects and `seeds/` run both services, and a file that no rule knows runs everything. When you add a top-level folder or a shared project, update those rules and the path filters of the `ci-*.yml` workflows.

Running the apps locally: `.claude/launch.json` defines `provisioning-ui` (Vite, port 5173, mocks on through `.env`), `provisioning-api` (port 5174, `http` launch profile) and `provisioning-worker` (Hangfire worker; port 8080 is its Prometheus metrics endpoint). Start them with the browser pane's `preview_start`. The API and the worker need SQL Server and Redis running locally:

```powershell
docker compose -f scripts/docker/docker-compose-sqlserver.yml up -d
docker compose -f scripts/docker/docker-compose-garnet.yml up -d    # Garnet, Redis-compatible
```

To run the UI against the real API instead of mocks, set `VITE_ENABLE_MOCKS=false`.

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
- **MSW mocks** (`src/provisioning-ui/src/mocks/handlers.ts`): match URLs with `*/api/v1/...`, so the mocks work whatever `api.baseUrl` is in `public/config/app-config.json` (the only source of the API address).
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
- **Provisioning** (`src/Provisioning/` + `src/Workers/SmartInventory.Provisioning.Worker` + `src/provisioning-ui`): platform administration via minimal APIs, authenticated with Microsoft Entra ID (ADR 0006). It reuses `SmartInventory.Domain` and `SmartInventory.Identity.*` (where `AuthDbContext`, `Tenant`, and memberships live) rather than calling the Inventory API. It owns the writes to tenants and memberships, except that a tenant admin adds `Manager` and `Member` users through the Inventory API (`POST /api/v1/users`, ADR 0006 §4).
- `src/Common/SmartInventory.Common` is shared by both.

### Pragmatic Clean Architecture + vertical slices

`Domain` → `Application` → `Infrastructure` → `API`, with these deliberate choices:

- **No repositories or unit-of-work classes.** Handlers use `IApplicationDbContext` / `IAuthDbContext` directly. Don't introduce a repository layer.
- **CQRS-lite with MediatR:** each feature folder in `Application/Features/<Feature>/` holds `Commands/`, `Queries/`, and `DTO/`; each operation has its Command/Query, Handler, and Validator side by side, implementing `ICommand`/`IQuery` and `ICommandHandler`/`IQueryHandler`.
- **Pipeline behaviors** (`Application/Common/Behaviors`): Logging → Validation (FluentValidation, throws `ValidationException`) → UnitOfWork (calls `SaveChangesAsync` on the Inventory and Auth contexts). Handlers generally shouldn't save themselves.
- **UnitOfWork saves only when the handler returns normally.** A handler that must save a state change and still report a failure (e.g. an invitation opened after it expired: the request becomes `Expired`, the caller gets 410) returns a result value and lets the endpoint map it; throwing would discard the change.
- **Validation happens twice, on purpose:** API-layer validators validate the HTTP request models in `*.Contracts`, and Application-layer validators validate commands.
- **Mapping:** Mapster maps Contracts ↔ Application DTOs in the API layer. Both APIs register their rules in `Mappings/MappingConfig.cs`, called from `Program.cs`. Keep DTO property names matching the entity and contract so they map by convention; the Provisioning unit tests compile the whole Mapster configuration.
- **Status lifecycles live in the domain entity:** private setters, a table of allowed transitions, and one public `UpdateStatus` that dispatches to a private method per transition (see `TenantRequest`). Handlers hold no transition rules. Invalid transitions throw a domain exception that `GlobalExceptionHandler` maps to 409.
- **Errors:** `GlobalExceptionHandler` middleware in each API translates exceptions (`EntityNotFoundException`, `ValidationException`, `TenantException`, etc.) to HTTP responses.

### Tenancy (ADRs 0002–0005): the part most likely to bite

- Pool model: shared schema with a `TenantId` discriminator on entities implementing `ITenantEntity`.
- **Resolution:** pipeline order in `SmartInventory.API/Program.cs` is rate limiter → CORS → `UseAuthentication` → `UseAuthorization` → `TenantResolutionMiddleware` → `TenantContextMiddleware`, so tenant context is not available to authorization policies. `TenantResolutionMiddleware` runs on every request and is what serves unauthenticated calls (login, refresh): it reads the slug (subdomain first, request-header fallback), looks it up via `GetTenantBySlugQuery` (cached), and sets a resolved tenant id. Login takes the tenant from that slug; a refresh takes it from the stored `RefreshToken.TenantId`, and a slug of another tenant is rejected (403). `TenantContextMiddleware` skips anonymous endpoints; otherwise the JWT `tenantid`/`tenantrole` claims are the source of truth, validated on every request against an uncached `GetTenantMembershipsQuery` DB lookup, which also rejects an inactive user (`User.IsActive`). A slug that disagrees with the token's tenant is rejected (403); a request header must never override the token's tenant.
- **Isolation is enforced in `SmartInventoryDbContext`, not in handlers:** a global query filter on every `ITenantEntity` that fails closed (no tenant → no rows), and `SaveChangesAsync` overwrites `TenantId` on insert and rejects cross-tenant modify/delete. Don't add manual `Where(x => x.TenantId == ...)` filters. Treat any `IgnoreQueryFilters()`, `ExecuteUpdate`, or `ExecuteDelete` on tenant entities as a security-sensitive change.
- **Cache keys** must come from the injected `ICacheKeyFactory` (tenant-prefixed); there is no static key helper.
- **S3 keys** are `tenants/{tenantId}/...`; `IFileStorageService` is a singleton and receives `ITenantContext` per call.
- `IAuthDbContext` is intentionally not tenant-filtered.

### Provisioning flow and background jobs

- Creating a tenant request raises no event and queues no job. When an operator accepts it (status `Requested` → `Invited`), the entity raises `TenantRequestInvitedEvent`; `TenantRequestInvitedEventHandler` enqueues `IInviteTenantRequestJob` through `IJobScheduler`, implemented with Hangfire in `Provisioning.Infrastructure`. Job implementations live in `Provisioning.Jobs`; queue names are in `JobQueues`. `IProvisionTenantRequestJob` is kept as an interface for the future provisioning step and has no implementation yet.
- **Domain events are published after the save:** `AuthDbContext.SaveChangesAsync` calls `base.SaveChangesAsync` first, then publishes the events. An event handler's entity changes are never saved, so handlers only enqueue jobs (which then see committed data).
- API and worker must share the same `ConnectionStrings:HangfireDb`. `Hangfire:UseInternalServer` is `false` by default, so the worker must be running for jobs to execute; only the API's internal server consumes the `cleanup` queue.
- Provisioning workflows are expected to be idempotent and retryable, and to record progress/failure state (ADR 0006).
- Inventory background jobs also use Hangfire (Quartz.NET was replaced, ADR 0006 §7). Unlike Provisioning, the Inventory API hosts its own Hangfire server (queues `inventory-jobs`, `notifications-jobs`, `default`); jobs live in `SmartInventory.Infrastructure/BackgroundJobs` and recurring schedules are registered in `HostedServices/HangfireJobRegistrationService`.

### Generated API contract (UI ↔ Provisioning API)

Building the Provisioning API writes `src/Provisioning/SmartInventory.Provisioning.API/openapi/SmartInventory.Provisioning.API.json` (`OpenApiGenerateDocumentsOnBuild`). The UI generates its TypeScript client from that file, and CI fails if `src/provisioning-ui/src/generated` is stale. After changing Provisioning endpoints or contracts: build the API, run `npm run generate:contracts`, and commit both the JSON and the generated client.

Provisioning endpoint conventions:

- Admin endpoints are minimal APIs under `/api/v1/...`.
- A fallback authorization policy (`AddAuthorizationConfiguration` in the API's `DependencyInjection.cs`) requires an authenticated user on every mapped endpoint without a policy of its own, such as OpenAPI. Public endpoints go in `PublicEndpoints.cs` under `/api/v1/public/...` and must call `.AllowAnonymous()`. The Hangfire dashboard is middleware, not an endpoint, and its `HangfireAuthorizationFilter` evaluates the `CanAccessHangfire` policy.
- Admin endpoints must name a policy: `.RequireAuthorization(ProvisioningPolicies.X)`. Roles (Entra app roles) and the roles of each policy live only in `SmartInventory.Provisioning.API/Authorization`. `src/config/featuremapping.json` maps policies to the UI capability names that `GET /api/v1/whoami` returns; the API does not start if it names an unknown policy. The UI hides elements by capability (`useOperatorContext`), but only the API policies are a security control.
- With mocks on, the UI user is a `PlatformAdmin`; set the `mock-role` key in `localStorage` to another role (or `none`) to change it.
- A simple status change is `PATCH /resources/{id}` with `{ "status": ... }`; more complex workflow steps use custom methods or a status sub-resource. The API validator limits which statuses each caller may set.
- Declare GET query parameters as plain lambda parameters with defaults, not `[AsParameters]` classes, so the generated client gets optional camelCase parameters.

### Conventions

- **Secrets and one-time codes** (invitation codes, tokens): generate them with `RandomNumberGenerator` (Base64Url) and store only their hash (`Hash` in `SmartInventory.Identity.Abstractions/Security`, shared by both services). Never log them or put them in exception messages.
- **New passwords:** validate them with the `Password()` rule (`RuleBuilderExtensions` in `SmartInventory.Identity.Abstractions/Security`), the one password policy of both services.
- **EF Core, child entities with a preset key:** when you add a child entity whose Guid key is already set, call `DbSet.Add` explicitly. Because keys have `HasDefaultValueSql`, change detection on the parent's navigation treats a set key as an existing row (Modified, not Added): the save issues an `UPDATE` that matches nothing and fails with `DbUpdateConcurrencyException`.

### Auth defaults

- **Inventory API:** every controller action must name a policy, `[Authorize(Policy = PolicyConstants.X)]`, or be `[AllowAnonymous]`; a unit test (`EndpointPoliciesTests`) checks it and holds the expected policy of each endpoint, so add new endpoints there. The policies read the `tenantrole` claim: `MemberPolicy` (every role) for reads, `OperatorPolicy` (Admin, Manager) for daily writes, `AdminPolicy` (Admin) for deletes, warehouses and users. Endpoints also require a valid tenant membership unless they are anonymous. Only `/health` is public. `/health/ready`, `/health/live`, `/metrics`, Scalar, and OpenAPI also require auth.
- **Provisioning API:** the fallback policy requires an authenticated Entra user everywhere unless the endpoint calls `.AllowAnonymous()`. Only `/`, `/metrics` and the `/api/v1/public/...` endpoints are anonymous. The admin endpoints, `/health`, `/healthz` and the Hangfire dashboard also require a role (`PlatformAdmin`, `PlatformOperator` or `InvitationApprover`, depending on the policy); OpenAPI needs only an authenticated user. There is no tenant membership check.

## Known gaps

Known gaps and technical debt live only in `docs/KNOWN_ISSUES.md`. Read it before working on an affected area, add new gaps there (other documents link to it instead of repeating an item), and remove an item in the commit that fixes it.
