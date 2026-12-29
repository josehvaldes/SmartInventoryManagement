# Feature 0006 Tenant Setup for Existing Owners

## Status: 
Accepted

## Date: 
2026-12-23

## Context
A user can have memberships in several tenants with a different role in each (ADR 0002). Feature 0005 does not cover that case: the setup form always creates a new `User`, so an owner whose email is already registered gets `409` and cannot finish the setup.

This feature lets an owner who already has an account set up a new tenant with it. There is still no Inventory UI; the change is limited to the Provisioning API and the provisioning UI.

## Decision

### 1. The server detects the existing owner

The invitation was sent to `TenantRequest.OwnerEmail`, and `Users.Email` is unique. If a user has that email, the owner already has an account. The owner is not asked.

- `POST /api/v1/public/acceptinvitation` also returns `ownerHasAccount` (`bool`): `true` when a user has the owner's email, active or not.
- Only a caller with a valid invitation code gets this value, so the endpoint does not let anonymous callers look up emails.

### 2. The owner proves the account with its password

The invitation code proves access to the invitation, and a link can be forwarded. The code alone must not be enough to act on an existing account, so the owner also enters their current password.

*Existing owner form*

Tenant name: **not editable**
Slug: **not editable**
Email: **not editable**
Password: **editable** (the current password of the account)
Default Role : [Admin]  **Not Editable**

There is no username, name or confirm password: the account already has them.

### 3. Endpoint

`POST /api/v1/public/tenantsetup/existing-owner` (in `PublicEndpoints.cs`, `.AllowAnonymous()`) with body `{ code, password }`.

- It uses the `AuthEndpoints` rate limit policy (`.RequireRateLimiting("AuthEndpoints")`), because it verifies a password.
- Both fields are required. The password rules for new passwords are not applied: an existing password may be older than them.

| Response | When |
|---|---|
| `200` with the same body as `tenantsetup` | The tenant is set up |
| `401` | Wrong password or inactive user, with the same message for both |
| `404` | Unknown code |
| `409` | Request not `Provisioning`, invitation not accepted, slug taken, or no user has the owner's email |
| `422` | Missing code or password |
| `429` | Too many attempts |

### 4. Command

`ExistingOwnerTenantSetupCommand` + handler + validator in `Application/Features/TenantSetup/Commands`. It implements `ISensitiveRequest`, so its content is not logged.

The handler, in one unit of work:

1. Loads the request by the code hash and validates that the invitation is accepted and the request is `Provisioning`.
2. Finds the user by `TenantRequest.OwnerEmail`.
3. Verifies the password with `IPasswordHasher<User>` and checks `IsActive`. A failure throws `UnauthorizedAccessException` (already mapped to `401`).
4. Checks that no tenant uses the slug.
5. Creates the tenant and an `Admin` membership for the existing user, and completes the request.

The handler **never changes the existing user**: not the password, name, username or `IsActive`. `PasswordVerificationResult.SuccessRehashNeeded` counts as success and the hash is left as it is. Memberships in other tenants are not touched.

### 5. Shared setup code

The two setup handlers differ only in where the user comes from. The common part moves from `TenantSetupCommandHandler` to a small application service in `Application/Features/TenantSetup` (`ITenantSetupService`):

- load the request by code and validate that it can be set up;
- check that the slug is free;
- create the tenant and the `Admin` membership for a user id, and complete the request.

It is an application service, not a domain service, because it queries `IAuthDbContext`. It does not save: `UnitOfWorkBehavior` does. The behaviour of feature 0005 does not change.

### 6. Inventory API

No change. Login finds the membership by the user and the resolved tenant slug, so the owner uses the same username and password with either slug and gets a token for that tenant.

### 7. UI

- `TenantProvisioningWelcome` shows the existing owner form when `ownerHasAccount` is `true`, and the form of feature 0005 otherwise.
- The form explains why it asks for a password: "You already have an account with this email. Enter its password to set up the new tenant."
- `401` shows an error on the password field and keeps the form open; `429` asks the owner to wait and try again.
- On success it navigates to the same `TenantRegistrationComplete` page.
- The "not supported yet" message of feature 0005 is replaced: a `409` on the email now means that the account was created after the page was loaded, so the UI asks the owner to open the invitation link again.
- MSW handlers: the new endpoint (success, `401`) and `ownerHasAccount` in the `acceptinvitation` response.

### 8. ADR

ADR 0006 states that the Provisioning API "will not implement a separate local username/password authentication system". This feature verifies the password of an existing Inventory account once, as proof of ownership. It issues no token and creates no session, and it stores no second password. ADR 0006 gets a short note saying so.

### Alternatives considered

- **An "Already a member?" check box asking for the username and email.** Rejected: neither is a secret, and the server already knows the answer.
- **Link the account with the invitation code only.** Rejected: a forwarded or leaked link would be enough to act on someone's account.
- **One endpoint with optional fields.** Rejected: the validation would depend on which fields are present. Two small commands have clear contracts.
- **Sign in through the Inventory API and send its token.** Rejected: ADR 0006 does not allow Inventory tokens in Provisioning.

### Out of scope

- An owner registered with a different email. They are treated as a new owner; to use their account they must request the tenant with the registered email.
- Password recovery. An owner who forgot the password cannot complete the setup.
- Inviting other users to a tenant, and switching tenants without logging in again. When this feature was written, the Inventory API allowed an implicit switch through the refresh token (KI-027); [feature 0007](0007-inventory-session-hardening.md) removed it, so changing tenant needs a new login.

## Implementation slices

1. **Application**: `ITenantSetupService` extracted from `TenantSetupCommandHandler`; `ExistingOwnerTenantSetupCommand`, handler and validator; `ownerHasAccount` in `AcceptTenantInvitationResultDto`; unit tests.
2. **API**: the endpoint with its rate limit policy, contract and validator; `ownerHasAccount` in `AcceptTenantInvitationResponse`; build the API, run `npm run generate:contracts`, commit the OpenAPI JSON and the generated client; ADR 0006 note; unit tests.
3. **UI**: the existing owner form, the API hook, MSW handlers and Playwright tests.

There are no entity changes and no EF migration.

## Acceptance criteria
- [ ] An owner with an account can set up a new tenant with the invitation code and their current password.
- [ ] The setup creates an `Active` tenant and an `Admin` membership, completes the request, and creates no user.
- [ ] The existing user and their other memberships do not change.
- [ ] A wrong password or an inactive user returns `401` and changes nothing.
- [ ] The owner can log in to the Inventory API with the same credentials and either tenant slug. *(The automated test is deferred, see S11.)*
- [ ] The setup of a new owner (feature 0005) works as before.

## Testing scenarios
One row per behaviour, written as Given/When/Then. **Level** says where the scenario is tested:
- `Unit`: written with the slice (mandatory).
- `Integration`: written by the developer after the slices are done; the AI does not add integration tests unless told to.
- `E2E`: Playwright, only when the feature asks for it.

| # | Slice | Given | When | Then | Level |
|---|---|---|---|---|---|
| S1 | 1 | A user with the owner's email | The invitation is accepted | `ownerHasAccount` is `true` | Unit |
| S2 | 1 | No user with the owner's email | The invitation is accepted | `ownerHasAccount` is `false` | Unit |
| S3 | 1 | An existing user and the correct password | The command is handled | A tenant and an `Admin` membership for that user are added, no user is added, and the request is `Completed` | Unit |
| S4 | 1 | An existing user and the correct password | The command is handled | The user's password hash, name and username are unchanged | Unit |
| S5 | 1 | A wrong password | The command is handled | `UnauthorizedAccessException`, and nothing is added | Unit |
| S6 | 1 | An inactive user and the correct password | The command is handled | The same exception and message as S5 | Unit |
| S7 | 1 | No user with the owner's email | The command is handled | A conflict, and nothing is added | Unit |
| S8 | 1 | An unknown code | The command is handled | `EntityNotFoundException` | Unit |
| S9 | 1 | A request already `Completed`, or a taken slug | The command is handled | A conflict, and nothing is added | Unit |
| S10 | 2 | A body without code or password | The API validator runs | It fails on that field | Unit |
| S11 | 2 | A `Member` of tenant A who owns the request for tenant B | `POST tenantsetup/existing-owner` | The owner has an active `Member` membership in A and an `Admin` one in B. *Deferred:* after logging in with each slug, `tenantrole` is `Member` in A and `Admin` in B | Integration |
| S12 | 2 | More attempts than `AuthEndpointsPermitLimit` in a minute | `POST tenantsetup/existing-owner` | `429` | Integration |
| S13 | 3 | `ownerHasAccount` is `true` (mocked) | The owner opens the activation link | The form asks only for the password | E2E |
| S14 | 3 | The correct password (mocked) | The owner submits | The completion page shows the tenant | E2E |
| S15 | 3 | A `401` from the API (mocked) | The owner submits | The error is shown on the password field and the form stays open | E2E |

## Tests
- Unit: S1–S10 in `tests/SmartInventory.Provisioning.UnitTests`. The unit tests of `TenantSetupCommandHandler` must keep passing after the extraction.
- Integration: S11 and S12 are written by the developer after the slices.
- Deferred from S11: the login to the Inventory API with each slug. It belongs to the Inventory tests, not to Provisioning, so this feature only tests that the setup stores the `Admin` membership and leaves the existing one and the user unchanged. The login of a user with memberships in two tenants is covered by S22 of [feature 0007](0007-inventory-session-hardening.md).
- E2E: S13–S15 in `tests/provisioning-ui-tests/e2e/public`, with mocked API responses.

## Definition of done
 - `./scripts/verify.ps1` ends with `All steps that ran passed.`
 - The OpenAPI JSON and `src/provisioning-ui/src/generated` are regenerated and committed.
 - Lint errors are fixed; warnings are listed for the developer's review, not fixed.
 - The limitation in feature 0005 (section 10) is marked as resolved by this feature.
 - Work on branch `features/0006-tenant-setup-existing-owner`; commit messages prefixed with `0006`.

## Open questions

- Is the note in ADR 0006 (see 8) acceptable, or should the password check be a decision of its own in a new ADR?
Answer: is acceptable.
## Related ADRS or Features
- ADR 0002: Multi-Tenant Isolation Model (a user can have several memberships)
- ADR 0004: Tenant resolution
- ADR 0006: Tenant Provisioning and Platform Administration
- Feature 0002 Invite Tenant Owner
- Feature 0005 Tenant Setup Form (must be finished first)
