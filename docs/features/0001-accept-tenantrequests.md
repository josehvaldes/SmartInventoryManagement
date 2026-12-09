# Feature 0001 Accept Tenant Requests

## Status:
Accepted

## Date: 2026/12/09

## Context
Anyone can submit a tenant request through the public form (`POST /public/tenantrequest`). The request is stored with status `Requested`, but nothing lets a platform administrator review it yet.

The Provisioning UI must list the tenant requests in `Requested` status and let an administrator **accept** or **reject** them. The terms follow the tenant request state machine in ADR 0006:

| Operator action | From | To |
|---|---|---|
| accept | `Requested` | `Invited` |
| reject | `Requested` | `Rejected` |

"Accept" is the action and `Invited` is the status it produces. Sending the invitation itself is **not** part of this feature (see Feature 0002).

## Scope

In scope:
- Domain rules for every tenant request status transition, enforced in `TenantRequest`.
- Generating the invitation code on `Requested → Invited` instead of on creation.
- Recording the decision: who accepted or rejected the request, when, and the reason.
- A `TenantRequestInvitedEvent`, raised on accept, with a handler that only logs.
- `GET /tenantrequests?status=` to list requests (replaces the empty placeholder endpoint).
- `PATCH /tenantrequests/{id}` to change a request's status (admin: accept or reject).
- A Provisioning UI page that lists the requested tenant requests and lets the admin accept or reject them.

Out of scope:
- The PlatformAdmin authorization policy (ADR 0006 known gap). Endpoints keep plain `RequireAuthorization()`.
- Sending the invitation (email, invitation expiry, the invitation job): **Feature 0002**.
- User-driven and system transitions (`Invited → Provisioning`, `Invited → Expired`, `Provisioning → Completed`). They will use custom methods or a status sub-resource, not this `PATCH`.
- Reorganizing the UI feature folders into public and administrative areas.

## Decisions

### 1. Domain: status transitions belong to `TenantRequest`

Follow the shape of a rich entity: private setters, guarded transitions, one domain event per meaningful transition.

1. **Private setters.** Make every `TenantRequest` property `{ get; private set; }`. Changes go only through `Create()` and `UpdateStatus()`. `TenantRequest` lives in the shared `SmartInventory.Domain`; check that nothing else assigns its properties (EF Core supports private setters).
2. **Transition table.** Declare the allowed transitions as a table (for example a static `Dictionary<TenantRequestStatus, TenantRequestStatus[]>`), not as a chain of `if` statements:

   | From | Allowed to |
   |---|---|
   | `Requested` | `Invited`, `Rejected` |
   | `Invited` | `Provisioning`, `Expired` |
   | `Provisioning` | `Completed` |
   | `Completed`, `Rejected`, `Expired` | none (terminal) |

   A transition to the **same** status is rejected like any other invalid transition (it is not a silent no-op), so a double-click or a second admin gets a clear 409.
3. **`UpdateStatus(newStatus, decidedBy, reason)`** is the single public entry point. It checks the table, throws on an invalid transition, then dispatches to a private method per target status so each transition's logic stays in one place:
   - `Accept(decidedBy, reason)` (`→ Invited`): generates the invitation code, records the decision, raises `TenantRequestInvitedEvent`. The reason is optional.
   - `Reject(decidedBy, reason)` (`→ Rejected`): requires a non-empty reason, records the decision.
   - The other targets only set the status for now. Their behavior comes with the features that use them.
4. **`InvalidStatusTransitionException`** in `SmartInventory.Domain/Exceptions`, carrying the request id, the current status and the requested status.
5. **Invitation code.** `Create()` no longer generates it; it is empty until the request is accepted. `GenerateInvitationCode()` moves into `Accept()`.
6. **Decision audit.** New properties on `TenantRequest`, set by `Accept()` and `Reject()`, and required by both:

   | Property | Value |
   |---|---|
   | `DecidedById` | the administrator's Entra object id (`oid` claim) |
   | `DecidedBy` | the administrator's display identity (`preferred_username` claim, falling back to `name`) |
   | `DecidedAt` | UTC time of the decision |
   | `DecisionReason` | optional on accept, required on reject |

   Add one Auth migration (`AuthDbContext`) for the four columns. `ErrorMessage` stays for provisioning failures.
7. **Events.**
   - Add `TenantRequestInvitedEvent` (same pattern as `TenantRequestCreatedEvent`). Its handler in `Provisioning.Application/Common/EventHandlers` only logs for now; Feature 0002 will enqueue the invitation job from it.
   - Keep `TenantRequestCreatedEventHandler` as the reference example of how events work. **Cleanup note:** it currently enqueues `ProvisionTenantRequestJob` on every new request, before any operator decision, which contradicts ADR 0006. It is left as is in this feature and will be removed or replaced later. Add a `// TODO` comment in the handler that points to this note.

### 2. Application: current user

The Provisioning API has no abstraction for the authenticated user yet. Add one:
- `ICurrentUserService` in `Provisioning.Application/Common/Interfaces`, exposing the user's id and display identity.
- Its implementation in the Provisioning API reads the Entra claims (`oid`, `preferred_username`, `name`) from `IHttpContextAccessor`.
- The `UpdateTenantRequestStatusCommandHandler` gets the decider from this service, not from the request body. A client must never send who made the decision.

### 3. API: list and status change

Follow the conventions of the existing endpoints, contracts and validators. Use `SmartInventory.Provisioning.Application/Features/TenantRequests/` as the reference for commands and queries.

#### `GET /tenantrequests`
- Replaces the empty placeholder in `TenantsEndpoints.cs`. Requires authentication.
- Query parameters: `status` (optional filter, defaults to `Requested`), `pageNumber` (default 1), `pageSize` (default 20, max 100).
- Sorted by creation date, oldest first (the queue an admin works through).
- Returns `PagedResponse<TenantRequestResponse>` (existing contract). Extend `TenantRequestResponse` if needed so each item carries: `id`, `tenantName`, `slug`, `ownerName`, `ownerEmail`, `phoneNumber`, `status`, created date.
- Application: `GetTenantRequestsQuery` + handler + validator (valid status value, paging bounds).

#### `PATCH /tenantrequests/{id}`
- Body: `{ "status": "Invited", "reason": "optional" }` or `{ "status": "Rejected", "reason": "required" }`.
- This endpoint is for the **admin** transitions only. The API validator accepts `status` values `Invited` and `Rejected`; any other value returns 422. `reason` is required when `status` is `Rejected` and optional when it is `Invited`. User and system transitions get their own endpoints in later features.
- Application: `UpdateTenantRequestStatusCommand(Id, Status, Reason)` + handler + validator. The handler loads the request, gets the decider from `ICurrentUserService`, calls `TenantRequest.UpdateStatus()` and lets the UnitOfWork behavior save. It contains no transition rules of its own.
- Responses:
  - `200 OK` with the updated `TenantRequestResponse`.
  - `404 Not Found` if the id does not exist (`EntityNotFoundException`).
  - `409 Conflict` on an invalid transition: map `InvalidStatusTransitionException` in the Provisioning `GlobalExceptionHandler`.
  - `422` on validation errors (existing mapping).

#### Public create response
`POST /public/tenantrequest` must no longer return `InvitationCode`: the person who submits the form must not receive the code that later proves the owner got the invitation. Remove it from that response.

### 4. UI: Requested tenant requests page

1. Build the API, then run `npm run generate:contracts` so the new endpoints are in `src/generated/api`. Commit the regenerated client and the OpenAPI JSON.
2. The dashboard already has a left menu (`AppSidebar` in `DashboardLayout`). Wire its existing "Requests" item to the new page by adding the matching route under the authenticated `DashboardLayout` in `App.tsx`.
3. Add a new feature folder `src/features/requested-tenant-requests/`. Do not reuse `features/tenant-request`, which is the public request form. The folders will be reorganized into public and administrative areas later.
4. The page shows the requests in `Requested` status in a table: tenant name, slug, owner name, owner email, phone, created date.
   - Each row has **one** action button. It opens a popup with an optional `reason` input and two buttons: **Accept** and **Reject**.
   - The reason is optional for Accept and required for Reject: Reject stays disabled until a reason is entered.
   - After a successful action the popup closes, the list refreshes and the row disappears.
   - Show loading, empty ("No pending requests") and error states. A 409 shows a message that the request was already handled, then refreshes the list.
5. Follow the patterns of the existing `tenant-request` feature:
   - hooks in the feature's `hooks/` folder,
   - API functions in `src/api/tenantRequests/` using the generated SDK from `@/generated/api`,
   - MSW handlers for both endpoints in `src/mocks/handlers.ts`, including a 409 case.

## Implementation slices
Implement in this order. Each slice ends with everything building and its tests passing.

1. **Domain:** transition table, `UpdateStatus`, `InvalidStatusTransitionException`, private setters, invitation code moved, decision audit properties + migration, `TenantRequestInvitedEvent` + logging handler, TODO note in `TenantRequestCreatedEventHandler`.
2. **API:** `ICurrentUserService`, `GET /tenantrequests`, `PATCH /tenantrequests/{id}`, 409 mapping, `InvitationCode` removed from the public create response, contracts regenerated.
3. **UI:** route, page, action popup, hooks, API functions, mocks.

## Acceptance criteria
- [ ] An administrator sees every `Requested` tenant request on the page linked from the "Requests" menu item.
- [ ] Accepting a request sets it to `Invited`, generates its invitation code, records who decided, when and the optional reason, and raises `TenantRequestInvitedEvent`.
- [ ] Rejecting a request requires a reason, sets it to `Rejected`, and records who decided, when and the reason.
- [ ] The decider comes from the authenticated user's claims, never from the request body.
- [ ] Any transition not in the table, including to the same status, throws `InvalidStatusTransitionException`, and the API returns 409.
- [ ] `PATCH /tenantrequests/{id}` returns 422 for any `status` other than `Invited` or `Rejected`, and for `Rejected` without a reason.
- [ ] A newly created request has no invitation code, and `POST /public/tenantrequest` does not return one.
- [ ] Both endpoints require authentication.
- [ ] The list refreshes after each action.

## Tests
Basic coverage, no more:
- Unit (`SmartInventory.Provisioning.UnitTests`):
  - domain transitions: every pair in the transition table, valid and invalid (parameterized); invitation code and audit set only on accept/reject; reason required on reject,
  - validators: API validator and command validator for the `PATCH` body, query validator for `GET`,
  - handlers: the list query and the status command.
- Playwright (`tests/provisioning-ui-tests`, mocked API): list shown, accept, reject with reason, Reject disabled without a reason, empty state, 409 message.
- No integration tests (project rule).

## Definition of done
- `dotnet build SmartInventory.Provisioning.slnx` and `dotnet test tests/SmartInventory.Provisioning.UnitTests` pass.
- `SmartInventoryManagement.slnx` still builds (shared `SmartInventory.Domain` changed).
- OpenAPI JSON and `src/provisioning-ui/src/generated` regenerated with `npm run generate:contracts` and committed.
- `npm run build` passes and the Playwright tests pass.
- `npm run lint` is run:
  - **errors** are fixed;
  - **warnings** are not fixed: list them in the hand-off for review.
  - `src/generated/api/**` and `src/components/ui/**` (shadcn) are out of scope; they are already in the ESLint `globalIgnores`.
- Work on branch `feature/0001-accept-tenantrequests`; commit messages prefixed with `0001`.

## Open questions
1. **Concurrency:** two admins acting on the same request at the same time. The same-status rule covers the common case; add a row version only if needed.

## Related ADRs or Features
- ADR 0006 Tenant provisioning (tenant request state machine)
- Feature 0002 Invite tenant owner (to be written): the invitation job triggered by `TenantRequestInvitedEvent`
