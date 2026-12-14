# Known gaps and technical debt

The only list of known gaps and technical debt in this repository. Other documents link here instead of repeating an item.

- Add an item with the next free ID (`KI-NNN`) under its area, and say where it comes from.
- Remove an item in the commit that fixes it. IDs are never reused.
- Work that an ADR or a feature doc puts out of scope by design stays in that document.

Next free ID: `KI-010`

## Provisioning

### KI-001 The platform-admin authorization policy is not implemented
Source: [ADR 0006](adr/0006-tenant-provisioning.md)

ADR 0006 requires a dedicated role or policy (for example, `PlatformAdmin`) on the provisioning endpoints. They only require an authenticated Entra user.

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
