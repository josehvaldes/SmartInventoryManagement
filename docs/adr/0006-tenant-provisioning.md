# ADR 0006: Tenant Provisioning and Platform Administration

## Status

Accepted

## Date

2026-11-26

## Context

SmartInventory is evolving from a tenant-aware Inventory API into a multi-tenant SaaS application. Tenant creation, onboarding, invitations, and tenant-membership administration are platform-level responsibilities. These operations do not require an inventory tenant context and should not introduce platform-administrator exceptions into the Inventory API's existing authentication and tenant-resolution pipeline.

The Inventory API currently authenticates users using its existing custom JWT flow and relies on tenant context and `TenantMembership` to authorize tenant-scoped access. That pipeline should remain tenant-oriented.

We need a way to administer tenants, invite their initial administrators and other users, manage memberships and roles, and inspect or retry provisioning operations. A platform administrator must be able to perform these tasks without being a member of an inventory tenant.

## Decision

### 1. Introduce a separate Provisioning API, worker, and SPA 

Create a dedicated Provisioning API, a Provisioning Service Worker, and a small SPA for platform-level tenant administration. They will be separate application hosts/boundaries from the Inventory API and its UI (if/when an inventory UI is built).

The Provisioning API will be responsible for platform and tenant-lifecycle operations, including:

- Creating tenants and managing tenant lifecycle/status.
- Creating and managing `TenantMembership` records and tenant-scoped roles, with the exception in section 4.
- Issuing, expiring, and resending invitations, including the initial tenant administrator invitation.
- Orchestrating tenant provisioning, recording its status, and supporting retries where appropriate.
- Providing the administration UI with tenant, membership, invitation, and provisioning-operation information.

The Inventory API remains responsible for inventory business capabilities and tenant-scoped access. It will not gain a platform-administrator role or tenantless-login exception to support provisioning.

The Provisioning Service Worker runs tenant provisioning and membership jobs in the background. It is part of the Provisioning boundary and shares its ownership of tenant and membership lifecycle writes.

### 2. Use Microsoft Entra ID for Provisioning authentication

Microsoft Entra ID will be the identity provider for the Provisioning API. Platform administrators will authenticate through Entra ID; the Provisioning API will authorize platform administration using dedicated app roles assigned to appropriately restricted identities or groups. The API maps the roles to policies, and every administration endpoint and the Hangfire dashboard requires one (feature 0003):

- `PlatformAdmin`: all the provisioning endpoints.
- `PlatformOperator`: the Hangfire dashboard and read access to tenant requests.
- `InvitationApprover`: lists tenant requests and accepts or rejects them.

The Prometheus endpoint (`/metrics`) is an exception: it is public so it can be scraped without a token, and it must be restricted at network level.

This does not replace or modify the Inventory API's current custom JWT authentication flow as part of this ADR. The two APIs will validate tokens for their own intended audiences and enforce their own authorization policies. Sharing an identity provider does not mean sharing an authorization boundary.

The Provisioning API will not implement a separate local username/password authentication system.

Note (feature 0006): when a tenant owner already has an Inventory account, the public tenant setup verifies the password of that account once, as proof of ownership. This is not an authentication system: it issues no token, creates no session and stores no second password.

### 3. Keep the existing monorepo and reuse shared assemblies

The Provisioning API will be added to the existing GitHub monorepo. Reuse the existing `SmartInventory.Domain` and `SmartInventory.Infrastructure` assemblies where doing so is appropriate to reduce duplicate code and prevent divergent tenant/membership definitions.

Reuse of shared code does not imply that the APIs must share controllers, endpoint contracts, authentication configuration, authorization policies, or application boundaries. Provisioning-specific logic and contracts should live in its own projects/modules.

### 4. Persist platform operations directly; no API-to-API calls initially

The Provisioning API will persist tenant and membership lifecycle changes directly to the database through its own application/persistence configuration. It may share the existing database infrastructure initially, but logical ownership of writes will be explicit:

- **Provisioning API and worker:** `Tenant`, `TenantMembership`, invitations, and provisioning-operation state.
- **Inventory API:** inventory-domain entities and inventory business rules.

The Inventory API may read membership/tenant data as required for tenant resolution and authorization, but tenant and membership lifecycle changes are owned by Provisioning, with one exception.

**Exception ([feature 0008](../features/0008-inventory-readiness.md)): a tenant admin adds the users of their tenant.** The ownership of these writes is split:

- **Provisioning** keeps the lifecycle of the tenant, its invitations and its first `Admin`.
- **The Inventory API** may add users and their `Manager` or `Member` memberships to the tenant of the caller, for an `Admin` of that tenant (`POST /api/v1/users`). It never creates an `Admin`, and it does not change or remove existing users or memberships.

The endpoint is not in Provisioning because Provisioning accepts only Entra ID users with a platform role, and a tenant admin is not one. The reasons for the original rule still hold: the endpoint is tenant-scoped, the tenant comes from the validated tenant context and never from the request, and it adds no platform role and no exception to tenant resolution.

How Provisioning will manage the managers and members of a tenant is not decided yet. Until it is, the tenant admin is responsible for adding them.

No synchronous API-to-API calls are required for the initial implementation. On-Behalf-Of (OBO) and other service-to-service communication patterns are deferred until a concrete cross-API use case justifies them. Database separation is also deferred.

### 5. Provisioning workflow

Tenant creation will be treated as a provisioning workflow rather than only a `Tenant` insert. The workflow should be designed to be retryable and idempotent, and should record progress/failure so a partially completed operation is not silently treated as successful.

The initial workflow is expected to cover tenant creation, default tenant data as needed, initial administrator invitation and membership setup, and a clear provisioning completion state. Detailed step orchestration, invitation acceptance, delivery mechanics, and retry strategy will be specified during implementation or in a follow-up decision if they require additional architectural choices.

### 6. Background job execution

Use Hangfire to execute provisioning jobs outside the request flow. The dedicated Provisioning Service Worker hosts a Hangfire server for the provisioning, notifications, and default queues. The API and worker must use the same Hangfire storage so the worker can consume jobs submitted by the API.

The Provisioning API can also host an internal Hangfire server, controlled by `Hangfire:UseInternalServer` in its configuration. The checked-in `appsettings.json` sets this to `false`: deploy the worker to process background jobs in this mode. Set it to `true` to run a server in the API process; this server listens to the provisioning, cleanup, notifications, and default queues. If both servers run, they consume their shared queues concurrently. The standalone worker does not consume the cleanup queue, so any cleanup jobs require a server configured to process that queue.

At least one appropriately configured server must be running for each queue with jobs to process. Job execution must preserve the workflow's idempotency, progress tracking, and failure handling requirements.

### 7. Replace Quartz.NET with Hangfire for Inventory background jobs

Hangfire becomes the single background-job framework for the solution, so the Inventory API no longer uses Quartz.NET. This supersedes the Quartz.NET references in ADR 0001 and ADR 0002 (see Superseded decisions).

- `SmartInventory.Infrastructure` registers a Hangfire client with SQL Server storage from `ConnectionStrings:HangfireDb`, and the Inventory API hosts its own Hangfire server for the `inventory-jobs`, `notifications-jobs`, and `default` queues. The server is not started during build-time OpenAPI document generation.
- `HangfireJobRegistrationService` registers the recurring jobs at startup: `LowStockCheckJob` (every 5 minutes, `inventory-jobs` queue; logic still pending) and `ExpiredRefreshTokenCleanupJob` (daily at 03:00, `inventory-jobs` queue).
- The Hangfire dashboard is exposed at `/hangfire`, protected by `HangfireAuthorizationFilter`.

## Superseded decisions

- **ADR 0001 / ADR 0002 — Quartz.NET.** Both records describe Inventory background jobs as Quartz jobs, and ADR 0002's roadmap plans "Quartz job scoping" for M6. Section 7 replaces Quartz.NET with Hangfire. The tenant-awareness requirement still applies: Inventory jobs that read tenant-owned data must iterate tenants and set the tenant context per tenant.

## Alternatives

### Add platform-administrator endpoints to the Inventory API

Rejected. It would mix platform-level and tenant-level security concerns and require exceptions in the Inventory API's tenant-oriented authentication/authorization pipeline.

### Add a platform identity type or special-case role to the Inventory API

Rejected for this scope. A tenantless platform identity or cross-tenant administrator role would weaken the simplicity of the current tenant-context assumptions and couple inventory authentication to platform administration.

### Build a second local username/password authentication system for Provisioning

Rejected. Entra ID will provide authentication, avoiding a second password-management and account-security implementation.

### Have Provisioning call the Inventory API for all provisioning actions

Deferred. There is no current need for API-to-API calls. Direct database persistence is simpler for the initial workflow, provided data ownership and invariants are explicit. OBO or another service-to-service approach can be evaluated when a real cross-API use case emerges.

### Split the platform/tenant registry into a separate database now

Deferred. Separate APIs and ownership boundaries can be established without introducing database separation yet. Database-per-tenant or other database isolation strategies remain future architectural options.

## Consequences

### Benefits

- Keeps the Inventory API's authentication and tenant-resolution pipeline tenant-oriented, without platform-admin exceptions.
- Separates platform administration and tenant lifecycle responsibilities from inventory business capabilities.
- Uses Entra ID for platform authentication rather than implementing a second local password system.
- Provides a focused administration UI for tenant onboarding, invitations, memberships, and provisioning status.
- Moves background job execution out of the API process when the dedicated worker is used, while allowing an internal server when needed.
- Establishes explicit ownership of tenant and membership writes.
- Preserves the monorepo and allows reuse of shared domain/infrastructure code.
- Leaves room for independent deployment, API-to-API communication, and database separation later without requiring them now.

### Trade-offs

- Adds an API host, worker, SPA, configuration surfaces, and deployment units to maintain.
- Requires separate authorization configuration and token audience validation for the Provisioning API.
- Shared assemblies must be managed carefully so reuse does not create accidental coupling between API boundaries.
- Provisioning writes directly to shared persistence, so the ownership rules and consistency invariants must be maintained.

### Risks and mitigations

- **Platform access is overly broad:** restrict the Entra app role/group assignment, give operators the narrowest role (`PlatformOperator` or `InvitationApprover` rather than `PlatformAdmin`), and require a role-based policy on all administration endpoints. `/metrics` is the public exception (see section 2).
- **Token accepted by the wrong API:** configure and validate API-specific audiences/scopes; do not accept Inventory tokens as Provisioning tokens or vice versa.
- **Partial provisioning or duplicate requests:** persist provisioning-operation state and use idempotent operations; expose failures and retry deliberately rather than activating incomplete tenants.
- **Background jobs remain unprocessed:** monitor worker availability and job failures, and ensure the API and active servers share Hangfire storage and cover all required queues.
- **Shared persistence coupling:** keep write ownership explicit and avoid allowing the Inventory API to mutate platform lifecycle records. Its only write to them is adding `Manager` and `Member` users to the tenant of the caller (section 4).
- **Invitation identity mismatch or abuse:** use secure, expiring invitation tokens and validate invitation acceptance against the intended tenant/email and membership state; implementation details will be defined when the invitation flow is designed.

## Related ADRs

- ADR 0001: Startup decoupling / provisioning-runner foundations (reuse where applicable). Its Quartz.NET references are superseded by §7.
- ADR 0002: Tenancy model. Its Quartz.NET job-scoping plan is superseded by §7.
- ADR 0004: Tenant resolution.
- ADR 0005: Tenant isolation.

## Implementation Notes

### Tenant Request State machine

```text 
stateDiagram-v2
  [*] --> requested
  requested --> invited: operator accepts
  requested --> rejected: operator rejects
  invited --> timeout: invitation expires
  invited --> provisioning: user accepts invitation
  provisioning --> completed: Forms filled-out, Onboarding completed
  expired --> [*]
  rejected --> [*]
  completed --> [*]
  
```

Tenant Request Provisioning state machine
```text
stateDiagram-v2
  [*] --> pending: tenant request is created
  pending --> failed: operation failed
  pending --> running: user filled-out the forms partially
  running --> completed: user completed the forms
  completed --> [*]
  failed --> [*]
```
