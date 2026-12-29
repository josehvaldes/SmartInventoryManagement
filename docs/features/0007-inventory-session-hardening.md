# Feature 0007 Inventory Session Hardening

## Status: 
Accepted

## Date: 
2026-12-29

## Context
The Inventory API logs users in with a username and password, returns a short-lived access token and keeps the session alive with a rotating refresh token in a cookie. The happy path works and has integration tests, but `LoginCommandHandler`, `RefreshTokenCommandHandler` and `RevokeTokenCommandHandler` have no unit tests, and the flow has these defects:

| Defect | Source |
|---|---|
| Deactivated users can log in, refresh and call the API | KI-012 |
| When a revoked refresh token is reused, the revocation of the active tokens is never saved | KI-010 |
| A refresh token issued for tenant A gives an access token for tenant B | KI-027, ADR 0004 (Isolation and security, note 1) |
| Refresh tokens are stored in plain text | KI-011 |
| Refresh tokens are written to the logs: `RefreshTokenCommand` and `RevokeTokenCommand` are not `ISensitiveRequest`, so `LoggingBehavior` logs their content | Found while writing this spec |

Feature 0006 made KI-027 relevant: one user can now be a `Member` of tenant A and the `Admin` of tenant B, so a token stolen in A can act as `Admin` in B.

This feature fixes the five defects and covers the session handlers with unit tests. There is no Inventory UI; the change is limited to the Inventory API and the shared identity projects.

## Decision

### 1. Inactive users are rejected everywhere

- **Login:** a user with `IsActive = false` gets the same `401` and message as a wrong password ("Invalid credentials"), as in feature 0006. The check runs after the password is verified.
- **Refresh:** an inactive user gets the same `401` as an unknown token.
- **Every authenticated request:** `GetTenantMembershipsQueryHandler` already reads the membership from the database on each request. It also loads the user, and `TenantMembershipDto` gets `UserIsActive`. `TenantContextMiddleware` answers `403 tenant_access_denied` when it is `false`, as it does for an inactive membership. Deactivating a user therefore takes effect on the next request, with no extra query.

### 2. Refresh tokens are stored as a hash

- `RefreshToken.Token` becomes `TokenHash` and `ReplacedByToken` becomes `ReplacedByTokenHash`: SHA-256 in upper-case hex, 64 characters, like `InvitationCodeHash`. The raw value exists only in the cookie. It has 512 random bits, so an unsalted hash is enough.
- Login, refresh and revoke hash the value before they store it or look it up.
- `Hash` moves from `SmartInventory.Provisioning.Application/Common/Security` to `SmartInventory.Identity.Abstractions/Security`, which both Application projects already reference. There is one hashing method for both services and no new project reference. `InvitationCode` stays in Provisioning.

### 3. A refresh token belongs to one tenant and one family

`RefreshToken` gets two required columns:

- `TenantId`: the tenant of the login that created it. Foreign key to `Tenants`, with cascade delete like `TenantMembership`.
- `FamilyId`: a new Guid for each login. Every token that rotates from that login keeps it. It is indexed, because the reuse check searches by it.

The rules live in the entity, with private setters:

- `RefreshToken.Issue(tokenHash, userId, tenantId, expiresAt)` starts a family.
- `Rotate(newTokenHash, expiresAt)` revokes the token, sets `ReplacedByTokenHash` and returns the new token with the same user, tenant and family. It throws if the token is already revoked.
- `Revoke()` can be called more than once.

### 4. The tenant of a refresh comes from the token

The refresh handler takes the tenant from `RefreshToken.TenantId`, not from the slug. A slug that resolves to another tenant is rejected with `403 tenant_mismatch`; a request without a slug works. This is the rule ADR 0004 already applies to access tokens: a slug from the client can be rejected, never obeyed.

To change tenant, the user logs in again with the other slug.

### 5. Reusing a token revokes its family, and the change is saved

`UnitOfWorkBehavior` saves only when the handler returns normally, so the handler must not throw after it revokes the tokens. It follows the accept invitation handler:

- `RefreshTokenCommand` returns a `RefreshTokenResult` with an outcome (`Refreshed` or `ReuseDetected`) and the `LoginResponse` when it was refreshed.
- On reuse, the handler revokes the active tokens of the **family**, logs a warning with the user id and the family id, and returns `ReuseDetected`.
- `SessionsController` throws `UnauthorizedAccessException` after `mediator.Send` returns, when the change is already saved. The response and the `AuthenticationErrors` metric are the same as for any other `401`.

The code today tries to revoke every active token of the user. Only the family is revoked because, once the change is really saved, revoking everything causes a loop: a second device still holds a token revoked by the first detection, its next refresh counts as another reuse, and it closes the session the user has just opened again.

**Logout revokes the family too.** `RevokeTokenCommandHandler` revokes the active tokens of the family of any known token, including one that is already revoked. Otherwise a logout with an old token (its refresh response was lost, or a thief rotated it first) would answer `204` and leave the active token working. The response is `204` in every case, and an already revoked token is logged as a warning.

### 6. Order of the refresh checks

| # | Check | Response | Changes saved |
|---|---|---|---|
| 1 | Unknown token | `401` | None |
| 2 | Revoked token (reuse), expired or not | `401` | The active tokens of the family are revoked |
| 3 | Expired token | `401` | None |
| 4 | The slug resolves to another tenant | `403 tenant_mismatch` | None |
| 5 | Inactive user | `401` | None |
| 6 | No active membership, or the tenant is not `Active` | `403 tenant_access_denied` | None |
| 7 | Valid | `200` with a new cookie | The token is rotated |

- The table starts after `TenantResolutionMiddleware`, which runs before the handler and rejects a bad slug on its own (ADR 0004, section 1): `400` if it is invalid, `404` if it is unknown and `403 tenant_inactive` if its tenant is not `Active`. In those cases no row applies: the reuse check does not run, and the caller gets no token. Row 6 therefore covers a tenant that is not `Active` only when no slug is sent, or while the slug lookup is still cached.
- Rows 1, 2, 3 and 5 return the same message, "Invalid or expired refresh token.", so the caller cannot tell them apart. Today the reuse has its own message.
- Reuse is checked before expiry. `ExpiredRefreshTokenCleanupJob` keeps the tokens for 30 days after they expire to detect reuse, but today an expired token is rejected before the reuse check, so keeping them has no effect.
- Reuse is also checked before the tenant, so sending the slug of another active tenant does not avoid the detection.
- The token is revoked only in row 7, after every check has passed.

### 7. Error code of a missing membership

Login and refresh answer `403` with `tenant_context_required` when the user has no active membership. ADR 0004 (section 2) says `tenant_access_denied`. The code changes to match the ADR; the status stays `403`.

### 8. Session commands are sensitive

`RefreshTokenCommand` and `RevokeTokenCommand` implement `ISensitiveRequest`, so `LoggingBehavior` logs only their name.

### 9. Database migration

One `AuthDbContext` migration, `HardenRefreshTokens`: deletes the rows of `Auth.RefreshTokens`, renames the two token columns and reduces them to 64 characters, and adds `TenantId` and `FamilyId` with their foreign key and index.

The existing rows are deleted because they hold raw tokens and nothing records their tenant. **Every user has to log in again once.** The expand, backfill and contract steps of ADR 0003 are not needed: there is nothing to backfill, and the Inventory API is not deployed (feature 0004).

`Down` also deletes the rows, because a hash cannot be turned back into a token.

### 10. Documents

- **ADR 0004:** section 2 says that the tenant of a refresh comes from the stored token; note 1 is marked as resolved by this feature.
- **`docs/KNOWN_ISSUES.md`:** KI-010, KI-011, KI-012 and KI-027 are removed in the commit that fixes each one. The two gaps listed under *Out of scope* are added.
- **`docs/architecture/smart-inventory-domain.md`:** the new properties of `RefreshToken`.
- **`CLAUDE.md`:** the new location of `Hash` in the secrets convention.

### Alternatives considered

- **Unit tests only, without fixing the defects.** Rejected: the tests would either fail or describe the wrong behaviour as correct.
- **An explicit, audited endpoint to switch tenant** (the other option in ADR 0004). Rejected for now: it needs a way to list the user's tenants and has no client yet. Binding the token does not prevent adding it later.
- **Revoke all the sessions of the user on reuse.** Rejected: see section 5.
- **Save inside the refresh handler before throwing.** Rejected: handlers do not save, and the accept invitation handler already set the pattern.
- **Hash the existing tokens in the migration** to keep the sessions. Rejected: their tenant would still be unknown.

### Out of scope

- **Two simultaneous refreshes with the same token.** Both can read it as active and create two valid tokens. The fix is a concurrency token on `RefreshToken` and a mapping for the conflict. Added to `KNOWN_ISSUES.md`.
- **Login timing.** An unknown username is answered faster than a wrong password, because no hash is verified, so response times can reveal which usernames exist. The rate limit reduces the risk. Added to `KNOWN_ISSUES.md`.
- **A grace period for reuse.** Two browser tabs that refresh one after the other with the same cookie look like a reuse and close that session. There is no Inventory UI yet; the feature that adds one must refresh from one place or add a grace period.
- **Access tokens after a reuse is detected.** They stay valid until they expire (15 minutes by default).
- Account lockout, password recovery and an endpoint to deactivate users.
- The role policies on the Inventory endpoints (KI-013).
- The Hangfire dashboard. It is middleware, not an endpoint, so `TenantContextMiddleware` does not check it and a deactivated user can open it until their access token expires (KI-018).

## Implementation slices

1. **Inactive users and logging**: `IsActive` at login, on refresh and in `TenantContextMiddleware`; the error code of a missing membership; `ISensitiveRequest` on the two commands; unit tests. Removes KI-012.
2. **Token storage**: `Hash` moved to `SmartInventory.Identity.Abstractions`; the `RefreshToken` entity with its methods, configuration and migration; login, refresh and revoke use the hash, the tenant and the family; unit tests; domain document and `CLAUDE.md`. Removes KI-011.
3. **Refresh rules**: tenant taken from the token, reuse as a result, the order of the checks, `SessionsController`; unit tests; ADR 0004; the new gaps in `KNOWN_ISSUES.md`. Removes KI-010 and KI-027.

The Provisioning projects change only in the `using` of `Hash`. No endpoint or contract changes, so the OpenAPI JSON and the generated client stay the same.

## Acceptance criteria
Each slice ends with everything building and its tests passing.

- [ ] A deactivated user cannot log in or refresh, and their access token is rejected on the next request.
- [ ] A login with a wrong password, an unknown username or an inactive user gives the same response.
- [ ] A refresh token never gives an access token for a tenant other than the one it was issued for.
- [ ] After a reused token is presented, the active token of that session no longer works, and the user's other sessions still do.
- [ ] After a logout, no refresh token of that session works, even if the cookie held an old one.
- [ ] `Auth.RefreshTokens` contains no raw token, and no refresh token appears in the logs.
- [ ] A user with memberships in two tenants can log in to each one with its slug and gets the role of that tenant.

## Testing scenarios
One row per behaviour, written as Given/When/Then. **Level** says where the scenario is tested:
- `Unit`: written with the slice (mandatory).
- `Integration`: written by the developer after the slices are done; the AI does not add integration tests unless told to.
- `E2E`: Playwright, only when the feature asks for it.

| # | Slice | Given | When | Then | Level |
|---|---|---|---|---|---|
| S1 | 1 | An active user, the correct password and an active membership | The login is handled | An access token for that membership is returned and one refresh token is added | Unit |
| S2 | 1 | An unknown username, a wrong password, or an inactive user with the correct password | The login is handled | `UnauthorizedAccessException` with the same message in the three cases, and nothing is added | Unit |
| S3 | 1 | No membership in the resolved tenant, an inactive membership, or a suspended tenant | The login is handled | `TenantException` `403 tenant_access_denied`, and nothing is added | Unit |
| S4 | 1 | A user with memberships in tenants A and B with different roles | The login is handled with each tenant resolved | The access token is generated with the membership of that tenant | Unit |
| S5 | 1 | A valid refresh token of an inactive user | The refresh is handled | `UnauthorizedAccessException`, and the token is not rotated | Unit |
| S6 | 1 | A membership whose user is inactive | `TenantContextMiddleware` runs | `403 tenant_access_denied`, and the next middleware is not called | Unit |
| S7 | 1 | A refresh or revoke command | `LoggingBehavior` runs | The log contains the command name and not the token | Unit |
| S8 | 2 | A login | The refresh token is added | It stores the hash of the returned value, the tenant and a new family | Unit |
| S9 | 2 | An active refresh token | `Rotate` is called | The token is revoked and points to the new hash; the new token has the same user, tenant and family | Unit |
| S10 | 2 | A revoked refresh token | `Rotate` is called | It throws | Unit |
| S11 | 2 | An active token | The revoke command is handled with its raw value | The token is revoked | Unit |
| S12 | 2 | An unknown token, or one whose whole family is revoked | The revoke command is handled | It finishes without an error and changes nothing | Unit |
| S13 | 3 | A valid token of tenant A, with the slug of A or without a slug | The refresh is handled | `Refreshed`, with an access token for A | Unit |
| S14 | 3 | A valid token of tenant A and a user who is also a member of B | The refresh is handled with the slug of B | `403 tenant_mismatch`, and the token is not rotated | Unit |
| S15 | 3 | A rotated token and the active token of its family | The refresh is handled with the rotated one | It returns `ReuseDetected` without throwing, and the active token is revoked | Unit |
| S16 | 3 | The same as S15, with another active session of the user | The refresh is handled with the rotated token | The other session is not revoked | Unit |
| S17 | 3 | A revoked token that has also expired | The refresh is handled | `ReuseDetected` | Unit |
| S18 | 3 | A revoked token of tenant A | The refresh is handled with the slug of B | `ReuseDetected`, not `tenant_mismatch` | Unit |
| S19 | 3 | An unknown token, or one that expired without being revoked | The refresh is handled | `UnauthorizedAccessException`, and nothing changes | Unit |
| S20 | 3 | A session that has been refreshed once | The first token is sent again, and then the second one | Both get `401` | Integration |
| S21 | 3 | A login in tenant A by a member of A and B | `POST refresh-token` with the slug of B | `403 tenant_mismatch` | Integration |
| S22 | 3 | A user who is a `Member` in A and an `Admin` in B | They log in with each slug | `tenantrole` is `Member` in A and `Admin` in B (deferred from feature 0006, S11) | Integration |
| S23 | 1 | A logged-in user who is then deactivated | They call an endpoint with their access token | `403 tenant_access_denied` | Integration |
| S24 | 2 | A login | The `Auth.RefreshTokens` row is read | It holds the hash of the cookie value, not the value | Integration |
| S25 | 3 | A rotated token, the active token of its family and another session of the user | The revoke command is handled with the rotated one | The active token is revoked, and the other session is not | Unit |
| S26 | 3 | A session that has been refreshed once | `POST revoke` with the first token, and then a refresh with the second one | `204`, and then `401` | Integration |

## Tests
- Unit: S1–S19 and S25 in `tests/SmartInventory.UnitTests/Auth`. `SecurityHelperTests` stays in the Provisioning unit tests with the new `using`.
- Integration: S20–S24 and S26 are written by the developer after the slices, in `tests/SmartInventory.IntegrationTests/Sessions`.
- **S20 is the test that proves KI-010 is fixed.** A unit test sees the tokens change in memory even when they are never saved. S15 only checks that the handler returns instead of throwing.
- S22 and S23 need a real access token, but the integration tests replace the authentication with `TestAuthHandler`, which always signs in the legacy user. S22 can read the claims of the returned token. S23 can deactivate the legacy user, and must activate it again because the `Auth` tables are not cleaned between tests.
- S21 and S22 need a user with two memberships, which the seed data does not have. The tests should add it themselves.

## Definition of done
 - `./scripts/verify.ps1` ends with `All steps that ran passed.`
 - The existing `SessionTests` pass without changes.
 - KI-010, KI-011, KI-012 and KI-027 are removed from `docs/KNOWN_ISSUES.md`, and the two new gaps are added.
 - ADR 0004 is updated.
 - Work on branch `features/0007-inventory-session-hardening`; commit messages prefixed with `0007`.

## Open questions

None. Answered on 2026-12-29:

- Is it acceptable that a reused token closes only that session, and not all the sessions of the user?
Answer: yes, for the reason in section 5. It adds the `FamilyId` column.
- Can the migration delete all the existing refresh tokens?
Answer: yes. Users log in again once, and only local databases should have rows.

## Related ADRS or Features
- ADR 0002: Multi-Tenant Isolation Model (a user can have several memberships)
- ADR 0003: Tenant expand, backfill, contract
- ADR 0004: Tenant resolution
- Feature 0002 Invite Tenant Owner (the hash and result patterns reused here)
- Feature 0006 Tenant Setup for Existing Owners (source of KI-027 and of S22)
