# Feature 0005 Tenant Setup Form

## Status: 
Accepted

## Date: 
2026-12-21

## Context
After the owner accepts the invitation (feature 0002), the tenant request is `Provisioning` and the provisioning UI shows an "Under construction" page. We must now collect the information the owner needs to set up the tenant's administrative account, and create the tenant itself.

Creating the owner's account is also the first time the platform assigns an Inventory role. The Inventory API has two role models today: the tenant-scoped `TenantMembership.Role` (ADR 0002) and the global `Role`/`UserRole` entities created at the beginning of the project. This feature settles on one.

## Decision

### 1. Tenant setup form

The owner fills in the form to create the tenant's first administrative account.

*Tenant setup Form*

Tenant information (from the tenant request, **not editable**):
Tenant name
Slug

Owner information:
Username: **editable**
Name: **editable** (prefilled with `TenantRequest.OwnerName`)
Email: **not editable** (prefilled with `TenantRequest.OwnerEmail`)
Password: **editable**
Confirm Password: **editable**
Default Role : [Admin]  **Not Editable**

- The email is the one the invitation was sent to, so it is not editable: ADR 0006 requires the acceptance to be validated against the intended email. The tenant name and slug were collected and checked when the request was created (feature 0001).
- The owner becomes a `User` with a `TenantMembership` in the new tenant whose role is `TenantRole.Admin`. The role is not taken from the request: the form shows it but does not send it, and the API sets it.

Field rules (API validator on the contract, Application validator on the command):

- Username: required, 3 to 100 characters, letters, digits, `.`, `-` and `_`.
- Name: required, at most 100 characters.
- Password: required, 12 to 128 characters, no composition rules (NIST SP 800-63B). Confirm Password must be equal; it is checked by the UI and the API validator, and is not passed to the command.
- The column lengths come from `UserConfiguration` (`Username`, `Name` and `Email` are 100).

### 2. Identifying the owner

The setup endpoint is public: the owner is not an Entra user (feature 0002). The invitation code is the credential, as in `acceptinvitation`; the `tenantRequestId` returned by `acceptinvitation` is not, because anyone who learns it could set up the tenant.

- The UI keeps the `code` it read from the query string and sends it again with the form.
- The handler hashes the code (`Hash.ComputeSha256Hash`) and loads the invitation with its request. Unknown code → `404`.
- The invitation must be accepted and the request must be `Provisioning`. `ExpiresAt` applies to accepting the invitation only: once accepted, the owner can complete the setup later.
- `POST /api/v1/public/acceptinvitation` returns more of the request so the UI can fill the form: `tenantName`, `slug`, `ownerName` and `ownerEmail`, next to the existing `tenantRequestId` and `status`. The caller already holds the code, so this reveals nothing new.

### 3. Tenant creation is one transaction

`POST /api/v1/public/tenantsetup` (in `PublicEndpoints.cs`, `.AllowAnonymous()`) with body `{ code, tenantUsername, ownerName, password, confirmPassword }`.

`TenantSetupCommand` + handler + validator in `Application/Features/TenantSetup/Commands`. The command implements `ISensitiveRequest`, so `LoggingBehavior` does not log its content. The password is never logged nor put in an exception message.

The handler, in one unit of work:

1. Loads the request by the code hash (see 2) and checks that the invitation is accepted and that the setup is not already completed. This runs before the slug check: after a completed setup the tenant exists, and the owner would be told that the slug is taken.
2. Checks that no tenant uses the slug and no user uses the username or the email. A conflict returns `409` with the name of the field in the `field` property of the problem details (`slug`, `username`, `email`, or `status` when the setup is already completed), never its value. A taken email means that the owner already has an account, which this feature does not support (see 10).
3. Creates the `Tenant` (`Tenant.Create(name, slug)`, status `Provisioning`) and moves it to `Active` with `UpdateStatus`.
4. Creates the `User` with `PasswordHash` from `IPasswordHasher<User>` and `IsActive = true`.
5. Creates the `TenantMembership` (`TenantMembership.Create(tenantId, userId, TenantRole.Admin)`, active).
6. Calls `tenantRequest.Complete(tenantId)`: `Provisioning → Completed`, and sets `TenantRequest.TenantId` and `CompletedAt`. It also removes the cached request.

`UnitOfWorkBehavior` saves everything in one `SaveChangesAsync`, so a failure leaves nothing behind and the owner can submit again. The entities have preset Guid keys, so they are added with `DbSet.Add` (see the EF Core convention in `CLAUDE.md`).

The steps run in the request, not in a Hangfire job. ADR 0006 §5 asks for a workflow that is retryable, idempotent and does not leave partial state; a single transaction meets that for these three inserts. `IProvisionTenantRequestJob` stays unimplemented, for later steps that need background work (default tenant data, a welcome email). ADR 0006 leaves the step orchestration to the implementation, so no ADR change is needed.

- Submitting again after success: the request is `Completed` and the API returns `409` with `field: "status"`.
- Two concurrent submissions: the unique indexes on `Tenants.Slug`, `Users.Username`, `Users.Email` and `TenantMemberships(TenantId, UserId)` keep the data consistent; the second one fails with `500`. This is recorded in `docs/KNOWN_ISSUES.md`.

Responses:

- `200` with `{ tenantId, userId, role, tenantStatus, tenantName, tenantSlug, tenantUsername, tenantOwnerEmail }`.
- `404` unknown code; `409` request not `Provisioning`, invitation not accepted, or slug/username/email already used; `422` validation errors.

Password hashing: Provisioning registers `IPasswordHasher<User>` with `PasswordHasher<User>` (`Microsoft.Extensions.Identity.Core`), the same implementation the Inventory API uses, so the owner can log in to the Inventory API with that password.

### 4. Domain changes for the setup

- `Tenant.Create(string name, string slug)`: status `Provisioning`. `Tenant.UpdateStatus` has a table of allowed transitions.
- `TenantMembership.Create(Guid tenantId, Guid userId, TenantRole role)`: `IsActive = true`, `JoinedAt` is the current UTC time.
- `TenantRequest.Complete(Guid tenantId)`: the `Provisioning → Completed` transition; it sets `TenantId` and `CompletedAt`. It is the only way to complete a request: `UpdateStatus(Completed)` throws, because it could not record the tenant. The handler checks that the invitation is accepted. The transition table is unchanged.
- `TenantRequest.TenantId` (`Guid?`): the tenant created from the request. An `AuthDbContext` migration adds the column.

- `User.CreateActive(name, username, email, passwordHash)`: no `tenantId` parameter. A user does not belong to a tenant; the link is the `TenantMembership`, and a user can have several.

### 5. Tenant roles come only from `TenantMembership`

The Inventory API has one role model: `TenantMembership.Role`, with the existing `TenantRole` values `Admin = 1`, `Manager = 2` and `Member = 3` (ADR 0002). A user's role belongs to a tenant, so the same user can be `Admin` in one tenant and `Member` in another.

- The set of roles is fixed. Tenants cannot create their own roles (see "Alternatives considered").
- There is no `Guest` role. A read-only user is a `Member`.
- The JWT already carries the role in the `tenantrole` claim, and `TenantContextMiddleware` checks it against the database on every authenticated request (ADR 0004).

### 6. Remove the global `Role` and `UserRole` entities

`Role` and `UserRole` were created at the beginning of the project as global (not tenant-scoped) roles. ADR 0002 kept them for "platform-level concerns like a future SaaS operator role", but ADR 0006 moved platform administration to the Provisioning API with Entra ID app roles and states that the Inventory API will not gain a platform-administrator role. They no longer have a purpose, and keeping them invites mistakes like KI-013, where the policies read the global role instead of the tenant role.

This feature removes them:

- Domain: delete `Role` and `UserRole`, and the `User.UserRoles` navigation.
- Persistence: remove `Roles` and `UserRoles` from `IAuthDbContext` and `AuthDbContext`, delete `RoleConfiguration` and `UserRoleConfiguration`, and remove the `UserRoles` relationship from `UserConfiguration`.
- Migration: add an `AuthDbContext` migration that drops `Auth.UserRoles` and `Auth.Roles`. `scripts/database/schema.sql` is deleted: the EF Core migrations are the source of truth for the schema.
- Authentication: `LoginCommandHandler` and `RefreshTokenCommandHandler` stop loading `UserRoles`, and `JwtTokenService.GenerateAccessToken` loses its `roles` parameter. The access token no longer contains `ClaimTypes.Role` claims.
- Integration tests: `TestAuthHandler` in `SmartInventory.IntegrationTests` stops adding `ClaimTypes.Role = "Admin"` and adds a `tenantrole` claim. This changes existing test infrastructure only; no integration test is added. The existing integration tests must keep passing.
- Seeds: `UserSeeder` creates the users with `User.CreateActive`, because `User` has a private constructor, and there are new seeders for tenant requests and invitations. Roles do not change: the seeder only sets `TenantMembership.Role` (`seeds/SmartInventory.Seeds/Data/tenant_memberships.json`).

Provisioning is not affected: its `ClaimTypes.Role` claims are Entra app roles and do not come from these tables.

Dropping the tables cannot be undone. Before the migration runs against a deployed database (Azure), check that `Auth.UserRoles` has no rows that are still needed.

### 7. Authorization policies read the tenant role

With the global roles gone, `AdminOnly` and `ManagerOnly` in `SmartInventory.API/DependencyInjection.cs` can no longer use `RequireRole`. 
The new Policies are the following: `AdminOnly`, `Operator` , `Member`
They are changed to check the `tenantrole` claim:

- `AdminOnly`: `tenantrole` is `Admin`.
- `Operator`: `tenantrole` is `Admin` or `Manager`.
- `Member`: `tenantrole` is `Admin` or `Manager` or `member`.

The policy names and the claim values come from constants (`TenantConstants` and `TenantRole`), not string literals.

`UseAuthorization` runs before `TenantContextMiddleware` (ADR 0004), so the policies see the signed `tenantrole` claim before it has been checked against the database. This is acceptable: a token whose role differs from the membership is still rejected by `TenantContextMiddleware` before the endpoint runs.

The policies are **not** applied to the Inventory endpoints in this feature (see "Open questions"): a later feature decides which policy each endpoint needs.

### 8. UI

- `TenantProvisioningWelcome`, after a successful `acceptinvitation`:
	- status `Provisioning` → shows the setup form (replaces "Under construction"), prefilled from the response;
	- status `Completed` → "This tenant is already set up";
	- the expired and invalid cases stay as in feature 0002.
- On submit it posts to `tenantsetup` with the `code` it kept. Server errors are shown on the form: `409` with the field that is taken, `422` with the field errors. When the field is the email, the form says: "An account with this email already exists. Setting up a tenant with an existing account is not supported yet." *(Message replaced by [feature 0006](0006-tenant-setup-existing-owner.md), section 7.)*
- On success it navigates to `TenantRegistrationComplete`, which shows the tenant name, slug, username, email and role, and explains that the owner signs in to the Inventory API with that slug. The data comes from the POST response (router state); there is no GET. Reloading the page keeps the data (the router state is in the browser history), opening it directly goes to the home page, and opening the invitation link again shows "This tenant is already set up".
- MSW handlers: `tenantsetup` (success, `409`) and the extended `acceptinvitation` response, matched with `*/api/v1/...`.

### 9. ADR and known issues

- ADR 0002 is updated: the global `Role`/`UserRole` entities are removed, and `TenantMembership.Role` is the only role model of the Inventory API.
- KI-013 is rewritten: the policies now check the tenant role, but no Inventory endpoint uses them yet.
- A new known issue records that concurrent setup submissions return `500` (see 3).

### 10. Known limitation: owners who already have an account

**Resolved by [feature 0006](0006-tenant-setup-existing-owner.md):** these owners set up the tenant with their existing account. The rest of this section describes the behaviour of feature 0005 alone.

The model lets a user have memberships in several tenants, but this feature always creates a new `User`. An owner whose email is already registered gets `409` and cannot complete the setup; the request stays `Provisioning`, so they can complete it with the same invitation link once feature 0006 is available.

This feature only keeps the way open for 0006: users are not tied to a tenant (see 4), and login already selects the membership by the tenant slug.

### Alternatives considered

- **Keep `Role` with constants (a `RoleDefinitions` class).** Rejected: it keeps two role models, and the global one would still not say which tenant a role applies to.
- **Seed fixed roles (`Administrator`, `User`, `Guest`) in the `Roles` table.** Rejected for the same reason, and the seeded rows would duplicate the `TenantRole` enum.
- **Custom roles per tenant.** Rejected: it needs a `TenantId` on `Role` (contradicting ADR 0002), a permission catalog, a role editor in the UI, permission checks per tenant on every request, and a guard against a tenant removing its last administrator. It adds a lot of work and risk without a real need.
- **Identify the owner by `tenantRequestId`.** Rejected: it is not a secret (see 2).
- **Create the tenant in `IProvisionTenantRequestJob`.** Rejected for now: the UI would have to poll for the result, and one transaction already gives the guarantees ADR 0006 asks for (see 3).

- **An "Already a member?" check box asking for the username and email.** Rejected: neither value is a secret, so they prove nothing, and the server can already tell from `TenantRequest.OwnerEmail` whether the owner has an account. Feature 0006 adds a separate flow.

## Implementation slices

1. **Inventory roles**: remove `Role`/`UserRole`, their configurations and the `User.UserRoles` navigation; `AuthDbContext` migration dropping the tables; `schema.sql` deleted; login, refresh token and `JwtTokenService` without global roles; `AdminOnly`/`Operator`/`Member` on the `tenantrole` claim; `TestAuthHandler`; ADR 0002 and KI-013 updated; unit tests.
2. **Provisioning domain + application**: `Tenant.Create`, `TenantMembership.Create`, `TenantRequest.Complete` and `TenantId` with its migration; `TenantSetupCommand`, handler and validator; `IPasswordHasher<User>` registration; the extended `AcceptTenantInvitation` result; the `409` mapping in `GlobalExceptionHandler`; unit tests.
3. **Provisioning API**: `POST /api/v1/public/tenantsetup`, contract request/response and validator, Mapster mappings, extended `AcceptTenantInvitationResponse`; build the API, run `npm run generate:contracts`, commit the OpenAPI JSON and the generated client; unit tests; known issue for concurrent submissions.
4. **UI**: the form in `TenantProvisioningWelcome.tsx`, the `TenantRegistrationComplete` page, the API hook, MSW handlers, Playwright tests for the form and the completion page.

## Acceptance criteria
- [ ] The `Role`/`UserRole` entities, their tables and all their references are removed, and the access token has no `ClaimTypes.Role` claim.
- [ ] `AdminOnly` and `Operator` and `Member` authorize from the `tenantrole` claim.
- [ ] Submitting the form with a valid code creates an `Active` tenant, an active user and an `Admin` membership, and moves the request to `Completed`, all in one transaction.
- [ ] The owner can log in to the Inventory API with the new username and password and the tenant slug. *(The automated test is deferred, see S12.)*
- [ ] Submitting again, or using a taken slug, username or email, returns `409` and changes nothing.
- [ ] The form in `TenantProvisioningWelcome.tsx` shows the tenant data and the owner email read-only, and after success the `TenantRegistrationComplete` page shows the new tenant.

## Testing scenarios
One row per behaviour, written as Given/When/Then. **Level** says where the scenario is tested:
- `Unit`: written with the slice (mandatory).
- `Integration`: written by the developer after the slices are done; the AI does not add integration tests unless told to.
- `E2E`: Playwright, only when the feature asks for it.

| # | Slice | Given | When | Then | Level |
|---|---|---|---|---|---|
| S1 | 1 | A user with an `Admin` membership | An access token is generated | It has `tenantid` and `tenantrole = Admin` and no `ClaimTypes.Role` claim | Unit |
| S2 | 1 | A principal with `tenantrole = Manager` | `Operator` and `AdminOnly` are evaluated | `Operator` succeeds, `AdminOnly` fails | Unit |
| S3 | 1 | A principal with `tenantrole = Member` | `Operator` is evaluated | It fails | Unit |
| S4 | 1 | An existing user with a membership | They log in and refresh the token | Both succeed without the removed tables | Integration |
| S5 | 2 | A `Provisioning` request with an accepted invitation | `Complete` is called | The status is `Completed` and `TenantId` is set | Unit |
| S6 | 2 | A request that is not `Provisioning` | `Complete` is called | `InvalidStatusTransitionException` is thrown | Unit |
| S7 | 2 | A valid code and free slug, username and email | `TenantSetupCommand` is handled | A tenant, a user with a hashed password and an `Admin` membership are added, and the request is `Completed` | Unit |
| S8 | 2 | An unknown code | `TenantSetupCommand` is handled | `EntityNotFoundException` | Unit |
| S9 | 2 | A username or email already used | `TenantSetupCommand` is handled | A conflict naming the field, and nothing is added | Unit |
| S10 | 2 | A request already `Completed` | `TenantSetupCommand` is handled | A conflict, and nothing is added | Unit |
| S11 | 3 | A request body with a short password, mismatched confirmation or invalid username | The API validator runs | It fails on that field | Unit |
| S12 | 3 | A valid code | `POST tenantsetup` | `200` with the tenant and owner data. *Deferred:* the owner can log in to the Inventory API | Integration |
| S13 | 3 | The same code after success | `POST tenantsetup` again | `409` | Integration |
| S14 | 4 | An accepted invitation (mocked) | The owner opens the activation link | The form shows the tenant name, slug and email read-only, and the role `Admin` | E2E |
| S15 | 4 | The form filled in | The owner submits it | The completion page shows the tenant and owner data | E2E |
| S16 | 4 | Mismatched passwords or a `409` from the API | The owner submits | The form shows the error on the field and stays open | E2E |
| S17 | 4 | An email that already has an account (mocked `409`) | The owner submits | The form shows the "not supported yet" message *(replaced by feature 0006, section 7)* | E2E |

## Tests
- Unit: S1–S3 in `tests/SmartInventory.UnitTests`; S5–S11 in `tests/SmartInventory.Provisioning.UnitTests`. Existing tests that build tokens or users with roles are updated.
- Integration: S4, S12 and S13 are written by the developer after the slices.
- Deferred from S12: the login of the new owner to the Inventory API. It belongs to the Inventory tests, not to Provisioning, so this feature only tests that the setup stores a valid password hash.
- E2E: S14–S17 in `tests/provisioning-ui-tests/e2e/public`, with mocked API responses.

## Definition of done
 - `./scripts/verify.ps1` ends with `All steps that ran passed.`
 - The unit and integration tests of Provisioning pass.
 - The unit and integration tests of Inventory pass.
 - The OpenAPI JSON and `src/provisioning-ui/src/generated` are regenerated and committed.
 - `npm run lint` is run: errors are fixed; warnings are listed for the developer's review, not fixed.
 - `README.md`, `docs/architecture/smart-inventory-architecture.md` and `docs/architecture/smart-inventory-domain.md` are up to date.
 - Work on branch `features/0005-tenant-setup-form`; commit messages prefixed with `0005`.

## Open questions

- Does this feature also apply `AdminOnly` and `Operator` and `Member` to the Inventory endpoints (for example product and warehouse writes, stock reduction), which would close KI-013, or is that a later feature?

Answer: the Inventory endpoints remain without authorization policies for now. A future feature will define the policies and roles each endpoint belongs to. Feature 0005 just sets up the bases and updates the known issue KI-013, which will focus on the need to add policies and roles to the endpoints based on `TenantMembership.Role`.

## Related ADRS or Features
- ADR 0002: Multi-Tenant Isolation Model (Pool with Shared Database + TenantId)
- ADR 0004: Tenant resolution (`tenantrole` claim, membership check)
- ADR 0006: Tenant Provisioning and Platform Administration
- Feature 0001 Accept Tenant Requests
- Feature 0002 Invite Tenant Owner
- Feature 0006 Tenant Setup for Existing Owners (removes the limitation in 10)


## Implementation notes Not included in the previous specification document
- A new `Datetime CompletedAt` property was added to the TenantRequests and added to EF in a new migration step `AddCompletedAtAndTenantIdToTenantRequest`
- the scripts/database/schema.sql has been deleted since the main source of trust is the code.