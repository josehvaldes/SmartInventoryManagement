# Known gaps and technical debt

The only list of known gaps and technical debt in this repository. Other documents link here instead of repeating an item.

- Add an item with the next free ID (`KI-NNN`) under its area, and say where it comes from.
- Remove an item in the commit that fixes it. IDs are never reused.
- Work that an ADR or a feature doc puts out of scope by design stays in that document.

Next free ID: `KI-028`

## Provisioning

### KI-002 Enqueuing the invitation job can fail after the request is accepted
Source: [feature 0002](features/0002-invite-tenant-owner.md)

Domain events are published after the save, so if `TenantRequestInvitedEventHandler` cannot enqueue `IInviteTenantRequestJob` (for example, the Hangfire database is down), the `PATCH` returns `500` but the request is already `Invited`. No job exists, so no invitation or email is created. Accepting again returns `409`, and the UI lists only `Requested` requests, so an operator cannot recover it from the UI. Hangfire retries do not help: they cover a job that fails, not one that was never enqueued. A later feature needs a recovery path, such as re-enqueuing from the UI or a recurring job that looks for `Invited` requests without an invitation.

### KI-003 Invitations cannot be resent
Source: [feature 0002](features/0002-invite-tenant-owner.md), [ADR 0006](adr/0006-tenant-provisioning.md)

ADR 0006 (section 1) makes Provisioning responsible for resending invitations, but feature 0002 does not implement it. The rule of one invitation per request (`CreateInvitation` and the unique index on `TenantRequestId`) blocks a second one, so the resend feature must decide whether to replace the existing invitation or allow several. After an invitation expires, the owner can only submit a new tenant request.

### KI-004 Invitations cannot be revoked
Source: [feature 0002](features/0002-invite-tenant-owner.md)

`TenantInvitation.RevokedAt` exists and accepting a revoked invitation is rejected, but nothing sets it: there is no revoke operation or endpoint. It is kept for a later feature (resend, cancel), so decide it together with KI-003.

### KI-005 Invitations that are never opened stay `Invited`
Source: [feature 0002](features/0002-invite-tenant-owner.md)

Expiration is lazy: a request becomes `Expired` only when someone opens the link after the expiration date. If nobody opens it, the request stays `Invited` ("zombie" invitation). A recurring cleanup job could mark these requests `Expired`.

### KI-006 `FakeEmailSender` is the only `IEmailSender`, in every environment
Source: [feature 0002](features/0002-invite-tenant-owner.md)

No email is sent: the message is only logged, including the activation URL with the raw code. There is no plan to build a real sender for now. One is needed before a real tenant owner can be invited, and `FakeEmailSender` must not be used with real invitations because anyone who can read the logs can accept them.

### KI-025 Concurrent tenant setup submissions return `500`
Source: `src/Provisioning/SmartInventory.Provisioning.Application/Features/TenantSetup`, features 0005 and 0006

Both setup handlers check that the slug is free before they save, and the one for new owners also checks the username and email. Two simultaneous submissions can both pass the checks; the unique indexes then reject the second save with a `DbUpdateException`, which `GlobalExceptionHandler` does not map, so the caller gets `500` instead of `409`. The data stays consistent, because each setup is saved in one transaction. The fix is to turn a unique index violation into the same `409` as the checks.

### KI-026 Behind a proxy, all clients share one rate limit
Source: `AddRateLimiterConfig` in `src/Provisioning/SmartInventory.Provisioning.API/DependencyInjection.cs`, [feature 0006](features/0006-tenant-setup-existing-owner.md)

The limits are counted per `RemoteIpAddress`, and the API does not read the forwarded headers. Behind the Azure Container Apps ingress (feature 0004) that address should be the proxy's, so all clients would share one count: 5 requests per minute for `tenantsetup/existing-owner`. One caller could then block every owner. This has not been checked in Azure. The fix is to configure the forwarded headers and trust only the ingress; trusting any proxy would let a caller choose its own address.

### KI-022 The Provisioning `/metrics` endpoint is public
Source: [feature 0003](features/0003-implement-authorization-policies.md)

It allows anonymous requests so Prometheus can scrape it without a token. Anyone who can reach the API can read the metrics, so a deployed environment must restrict the path at network level. Nothing in the repository does it yet.

### KI-023 The Provisioning Hangfire dashboard cannot be opened from a browser
Source: [feature 0003](features/0003-implement-authorization-policies.md)

The dashboard requires the `CanAccessHangfire` policy, but the API accepts only bearer tokens and a browser does not send one when it opens `/hangfire`. The answer is `401` whatever the role. A later feature needs an interactive sign-in for that path, such as Entra ID with a cookie.


## Provisioning UI

### KI-007 `@tanstack/react-query` is installed but not wired up
Source: `src/provisioning-ui/package.json`

There is no `QueryClientProvider`; the UI loads data with plain hooks.

## Inventory

### KI-008 `LowStockCheckJob` does nothing
Source: [ADR 0006](adr/0006-tenant-provisioning.md)

The recurring job runs every 5 minutes but only logs that it started and completed. The low-stock check itself is not written.

### KI-009 `SNSEventPublisher` does not publish events
Source: `src/Inventory/SmartInventory.Infrastructure.AWS/EventPublisher/SNSEventPublisher.cs`

It is the only registered `IIntegrationEventPublisher`, and it only logs a "not implemented" warning. Stock level changes (`StockLevelChangedEventHandler`) are therefore never published outside the API.

### KI-010 Detecting a reused refresh token does not revoke the active tokens
Source: `src/Inventory/SmartInventory.Application/Features/Auth/Commands/RefreshTokenCommandHandler.cs`

When a revoked token is presented again, `RevokeTokenFamilyAsync` marks the user's active tokens as revoked and the handler then throws. `UnitOfWorkBehavior` saves only when the handler returns normally, so the revocation is discarded. The caller gets `401`, but a stolen active token keeps working until it expires. The integration test for the replay checks only the `401`. The handler needs to return a result instead of throwing, as the accept invitation handler does.

### KI-011 Refresh tokens are stored in plain text
Source: `src/Inventory/SmartInventory.Identity.Infrastructure/Data/Configurations/RefreshTokenConfiguration.cs`

`RefreshToken.Token` and `ReplacedByToken` hold the raw values, so anyone who can read the `Auth.RefreshTokens` table can use the active tokens. Invitation codes already follow the rule of storing only the hash.

### KI-012 Deactivated users can log in
Source: `src/Inventory/SmartInventory.Application/Features/Auth/Commands/LoginCommandHandler.cs`

`User.IsActive` is never checked, at login, on refresh or on each request. Only the tenant membership and the tenant status are checked, so a user is blocked by deactivating their memberships, not their account.

### KI-027 A refresh token can switch the user to another tenant
Source: `src/Inventory/SmartInventory.Application/Features/Auth/Commands/RefreshTokenCommandHandler.cs`, [ADR 0004](adr/0004-tenant-resolution.md) (Isolation and security, note 1), [feature 0006](features/0006-tenant-setup-existing-owner.md)

`RefreshToken` does not store its tenant, so the handler picks the membership from the slug of the request. A refresh token issued for tenant A gives an access token for tenant B when the user has an active membership there, without the password and with the role of B. It never reaches a tenant where the user is not a member. Feature 0006 is the first flow that gives one user memberships in two tenants, so a stolen token of a `Member` in A can now act as `Admin` in B. ADR 0004 gives two options: store the tenant on the refresh token and require it to match, or make switching an explicit, audited endpoint.

### KI-013 The tenant role policies are not applied to the Inventory endpoints
Source: `src/Inventory/SmartInventory.API/DependencyInjection.cs`, feature 0005

The `AdminOnly`, `Operator` and `Member` policies check the role in the current tenant (`tenantrole` claim, from `TenantMembership.Role`), but no endpoint uses them: the controllers only have `[Authorize]`. Any active member of a tenant, whatever their role, can create and delete its products and warehouses and reduce its stock. A later feature must decide which policy each endpoint needs and apply it.

### KI-014 Concurrent stock reductions can lose an update
Source: `src/Inventory/SmartInventory.Infrastructure/Data/Configurations/StockConfiguration.cs`

`Stock` has no concurrency token. Two simultaneous requests can read the same quantity, both pass the availability check and write the same result, so more units are removed than the stock records. The check constraints do not prevent it, because the final quantity is still valid.

### KI-015 Insufficient stock returns `500`
Source: `src/Inventory/SmartInventory.API/Middleware/GlobalExceptionHandler.cs`

`InsufficientStockException` is a business rule failure, but the handler does not map it, so it falls to the default `500`. A `409` would fit. `RemoveStockTests` asserts the `500`, so the fix must change that test too.

### KI-016 Stock reductions leave no audit trail
Source: `src/Inventory/SmartInventory.Application/Features/Stocks/Commands/RemoveStockCommandHandler.cs`

No `StockTransaction` is created: `Stock.LastTransactionId` gets a random Guid that refers to nothing. `Stock.RemoveStock` also sets `LastStockTakeDate`, which is meant for the last physical count.

### KI-017 Product update, warehouse update and stock query have no endpoints
Source: `src/Inventory/SmartInventory.API/Controllers/V1`

`Product.UpdateDetails` and `GetStockByProductIdQuery` exist but nothing calls them from the API. Warehouses have no update operation at any layer.

### KI-018 Any authenticated user can open the Inventory Hangfire dashboard
Source: `src/Inventory/SmartInventory.API` (`HangfireAuthorizationFilter.cs`)

The filter checks only that the user is authenticated. The dashboard can retry, trigger and delete jobs, and it is not tenant-scoped. If both services use the same `HangfireDb`, it also shows the Provisioning jobs, which bypasses the `CanAccessHangfire` policy of the Provisioning dashboard. It needs a platform-level role, which the Inventory API does not have (ADR 0006).

### KI-024 The recurring job schedules are hard-coded
Source: `src/Inventory/SmartInventory.Infrastructure/HostedServices/HangfireJobRegistrationService.cs`

`LowStockCheckJob` (every 5 minutes) and `ExpiredRefreshTokenCleanupJob` (daily at 03:00 UTC) have their schedules in code, so changing or disabling one in an environment needs a new build. They should come from a settings class and `appsettings.json`, as the rate limits do.

## Inventory and Provisioning

### KI-019 Unexpected errors return the exception message to the client
Source: `GlobalExceptionHandler.cs` in both APIs

For a `500`, `ProblemDetails.Detail` is `exception.Message`, which can expose internal details such as database errors.

## CI and local setup

### KI-020 The worker is not built in CI, and the path filters miss shared projects
Source: `.github/workflows`

- No workflow builds `SmartInventory.Provisioning.Worker.slnx` or publishes the worker image.
- The Provisioning API workflow does not run for changes to the shared projects it compiles: `SmartInventory.Domain`, `SmartInventory.Identity.*` and `src/Common`.
- The Inventory API workflow does not run for changes to `src/Common`.
- The Provisioning API workflow filters on `src/Provisioning/SmartProvisioning.API/Dockerfile`, which does not exist. It has no effect, because `src/Provisioning/**` covers the real file.

### KI-021 `HangfireDb` is missing from the Aspire host
Source: `src/Inventory/SmartInventory.AspireAppHost/AppHost.cs`

The Inventory API needs `ConnectionStrings:HangfireDb`, but the Aspire host passes only SQL Server and Redis. Until then it must be set by hand.
