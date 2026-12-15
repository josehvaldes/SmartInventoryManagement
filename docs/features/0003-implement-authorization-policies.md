# Feature 0003 Implement authorization policies

## Status: 
Proposed 

## Date: 2026-12-14

## Context
The Provisioning API has no authorization policies. Any authenticated Entra user can access all the protected resources, including the Hangfire dashboard (KI-001, KI-018). The UI shows the same links to everyone.

ADR 0006 requires a dedicated role or policy for platform administration. This feature adds role-based policies to the API and makes the UI show only what the signed-in operator can use.

Out of scope:
- The Inventory API, including its Hangfire dashboard.
- Creating the Entra roles with IaC (Bicep). It is planned for later; for now the setup is manual (see 1).
- Opening the Hangfire dashboard from a browser (see 3). A later feature will solve it.
- New pages. Of the sidebar links, only `/requests` is functional.

## Decision

### 1. Entra ID roles (manual setup by the developer)

| Role (exact `value` in Entra) | Purpose |
|---|---|
| `PlatformAdmin` | Access to all provisioning endpoints |
| `PlatformOperator` | Hangfire dashboard, and read access to tenant requests. More can be added later |
| `InvitationApprover` | Lists tenant requests and accepts or rejects them. More can be added later |

- Define them as **app roles on the API's app registration**, not the UI's: the API reads them from the `roles` claim of its own access token.
- Assign the roles to the current operators **before deploying**. Operators without a role are locked out once the policies apply.
- A role change takes effect when the operator gets a new access token (signing out and in again forces it).

### 2. API policies

| Policy | PlatformAdmin | PlatformOperator | InvitationApprover |
|---|---|---|---|
| `CanAccessApiHealth` | ✔ | | |
| `CanAccessHangfire` | ✔ | ✔ | |
| `CanManageInvitations` | ✔ | ✔ | ✔ |
| `CanReviewTenantRequest` | ✔ | | ✔ |
| `CanAccessProvisioning` (at least one of the three roles) | ✔ | ✔ | ✔ |

- Register them in `AddAuthorizationConfiguration`. Role and policy names are constants, not repeated strings.
- `CanAccessProvisioning` has the same roles as `CanManageInvitations` today, but a different meaning: a future role must be added to the first and not necessarily to the second.
- Keep the fallback policy (authenticated user), so a new endpoint without a policy is never public by accident.

### 3. Endpoints

| Endpoint | Access |
|---|---|
| `GET /healthz` | `CanAccessApiHealth` |
| `GET /health` | `CanAccessApiHealth` |
| `GET /api/v1/tenantrequests` | `CanManageInvitations` |
| `PATCH /api/v1/tenantrequests/{id:guid}` | `CanReviewTenantRequest` |
| `GET /api/v1/whoami` (new) | `CanAccessProvisioning` |
| `/hangfire` (dashboard, middleware) | `CanAccessHangfire` |
| `GET /metrics` | Public (`.AllowAnonymous()`); today it requires authentication |
| OpenAPI JSON | No change: any authenticated user (fallback policy) |
| `GET /`, `/api/v1/public/...` | No change: public |

- No valid token → `401`. Valid token without the required role → `403`. Clients rely only on the status code, not on a response body.
- Declare the `403` (and `401`) responses of the protected `/api/v1` endpoints in the OpenAPI metadata.
- Hangfire: the dashboard is middleware, so endpoint policies do not apply to it. Its filter must evaluate the `CanAccessHangfire` policy through `IAuthorizationService`, not repeat the role names. If the filter becomes asynchronous (`DashboardOptions.AsyncAuthorization`), set `DashboardOptions.Authorization` to an empty list; its default allows only local requests.
- Known limitation: the API accepts only bearer tokens, and a browser does not send one when it opens `/hangfire`, so the answer there is `401` whatever the role. This already happens today. This feature only protects the dashboard with the policy; do not add cookie or OpenID Connect sign-in.
- `/metrics` is public so Prometheus can scrape it without a token. In a deployed environment it must be restricted at network level.

### 4. `GET /api/v1/whoami`

Returns the signed-in operator, their roles and their UI capabilities. Example for an operator with two roles:

```json
{
  "user": {
    "id": "entra-user-id",
    "displayName": "John Smith",
    "email": "john@company.com"
  },
  "roles": [
    "InvitationApprover",
    "PlatformOperator"
  ],
  "capabilities": [
    "hangfire.access",
    "invitations.manage",
    "tenant-requests.review"
  ]
}
```

- `id`: the Entra object id (`oid`).
- `displayName`: the `name` claim. Do not use `GetDisplayName()` (used by `CurrentUserService.UserName`): it prefers `preferred_username`, which is normally the sign-in address.
- `email`: the `email` claim, or `preferred_username` if it is missing; `null` if neither is present. Display only, never used for authorization.
- `roles`: only the three roles defined here; any other role in the token is ignored.
- `roles` and `capabilities` have no duplicates and are sorted alphabetically.
- An operator without any of the three roles gets `403`.
- The response models go in `SmartInventory.Provisioning.Contracts`. The endpoint reads only claims, so it needs no MediatR query and no database access.

### 5. Capability mapping

API policy names and UI capability names are kept separate. `/src/config/featuremapping.json` maps one to the other:

```json
{
  "CanAccessHangfire": ["hangfire.access"],
  "CanManageInvitations": ["invitations.manage"],
  "CanReviewTenantRequest": ["tenant-requests.review"]
}
```

- The roles of a policy are defined only in the API (see 2). The JSON file never mentions roles.
- The capability resolver (a static class) is a pure function: from the policies granted to the user and the mapping, it returns the capabilities. The endpoint finds the granted policies with `IAuthorizationService`, so `whoami` can never disagree with what the endpoints enforce.
- `CanAccessApiHealth` and `CanAccessProvisioning` have no capability because the UI has no feature for them.
- The file is outside the API project: link it in the `.csproj`, copy it to the build and publish output, and load it from the application's base directory. It must also work during the build-time OpenAPI generation and in the Docker image.
- The API fails at startup if the file is missing, is not valid JSON or names a policy that does not exist.

### 6. UI

- Connector function in `src/provisioning-ui/src/api/whoami/`, using the generated client and `ApiError` like the other ones.
- Load `whoami` once after sign-in, inside `MsalAuthGate`, and share it through a React context. Public routes must not call it.

| `whoami` result | What the UI shows |
|---|---|
| Loading | A loading state. No sidebar links or protected pages yet |
| `200` | The application, according to the capabilities |
| `403` | "You don't have access to this application", with a sign-out button |
| Other error | An error message with a Retry button |

- Sidebar (conditions in `AppSidebar.tsx` for now):
	- `/requests`: visible with `invitations.manage` **or** `tenant-requests.review`.
	- Home, Search and Settings: no change, always visible.
	- No Hangfire link in this feature.
- Opening `/requests` directly without either capability shows "You don't have access to this page" and does not call the tenant requests API.
- In the requests page, the Accept/Reject action (`TenantRequestDecisionPopover`) is shown only with `tenant-requests.review`. A `PlatformOperator` sees the list without it; otherwise the action would always end in `403`.
- Hiding elements is only for usability. The API policies are the security control.
- MSW: add a `*/api/v1/whoami` handler. It answers as `PlatformAdmin` by default, so `npm run dev` and the existing Playwright tests keep working. The role is selected with a `localStorage` key that the handler reads, which must also allow "no role" (`403`); Playwright sets it before the page loads.

## Implementation slices
0. **Test infrastructure** (its own commit): `TestAuthHandler` in the Provisioning integration tests gives the test user the `PlatformAdmin` role. Without it, the existing integration tests fail with `403` once the policies apply. No new integration tests.
1. **API**: roles, policies, endpoint access, Hangfire filter, public `/metrics`, `whoami` endpoint, capability resolver and mapping file, unit tests. Includes the OpenAPI JSON **and** the regenerated UI client, because `verify.ps1` fails if they don't match.
2. **UI**: `whoami` connector and context, access states, sidebar, requests page, MSW handler, Playwright tests. 
3. **Docs**: update the documents that describe the old behaviour:
	- `docs/KNOWN_ISSUES.md`: remove KI-001, reduce KI-018 to the Inventory dashboard, and add two new items: the public `/metrics` endpoint, and the Hangfire dashboard that cannot be opened from a browser.
	- `CLAUDE.md` (Provisioning endpoint conventions and Auth defaults) and `README.md` (authorization status and the Entra roles setup).
	- ADR 0006, section 2 and the "Platform access is overly broad" risk: name the three roles, and the public `/metrics` exception.

## Acceptance criteria
Each slice ends with everything building and its tests passing.
 - [ ] Every endpoint in section 3 allows exactly the roles listed there, and answers `401` without a token and `403` without the role.
 - [ ] The Hangfire dashboard rejects an authenticated user who has neither `PlatformAdmin` nor `PlatformOperator`.
 - [ ] `GET /metrics` answers without a token.
 - [ ] `whoami` returns the operator's data, roles and capabilities, and `403` for a user without roles.
 - [ ] Changing a capability name requires only `featuremapping.json` and the UI, not the API code.
 - [ ] The sidebar shows the `/requests` link only to operators who can use it.
 - [ ] A `PlatformOperator` can see the tenant requests but has no Accept/Reject action.
 - [ ] An operator without roles sees the "no access" message instead of the application.
 
## Testing scenarios
One row per behaviour, written as Given/When/Then. **Level** says where the scenario is tested:
- `Unit`: written with the slice (mandatory).
- `Integration`: written by the developer after the slices are done; the AI does not add integration tests unless told to.
- `E2E`: Playwright, only when the feature asks for it. **This feature asks for it: the AI writes the E2E scenarios in slice 2.**

| # | Slice | Given | When | Then | Level |
|---|---|---|---|---|---|
| S1 | 1 | A user with one of the three roles | Each policy is evaluated | The result matches the table in section 2, for every role and policy | Unit |
| S2 | 1 | An authenticated user with no role, or only an unknown role | Each policy is evaluated | All are denied | Unit |
| S3 | 1 | The granted policies of each role | The capabilities are resolved | Admin: all three. Operator: `hangfire.access`, `invitations.manage`. Approver: `invitations.manage`, `tenant-requests.review` | Unit |
| S4 | 1 | Policies of a user with several roles | The capabilities are resolved | They are combined, without duplicates and sorted | Unit |
| S5 | 1 | A granted policy that is not in the mapping | The capabilities are resolved | It is ignored, without an error | Unit |
| S6 | 1 | A mapping that names a policy that does not exist | The mapping is validated | It fails with a message that names the policy | Unit |
| S7 | 1 | The real `featuremapping.json` | It is loaded and validated | It is valid | Unit |
| S8 | 1 | Claims with and without `email` and `preferred_username` | The `whoami` user is built | `displayName` comes from `name`; `email` follows the order in section 4 | Unit |
| S9 | 1 | No token | Each protected endpoint is called | `401` | Integration |
| S10 | 1 | A user with no role | `GET /whoami` and `GET /tenantrequests` | `403` | Integration |
| S11 | 1 | A `PlatformOperator` | `GET`, then `PATCH`, on tenant requests | `200`, then `403` and the request does not change | Integration |
| S12 | 1 | An `InvitationApprover` | `PATCH` on a `Requested` tenant request | `200` | Integration |
| S13 | 1 | An `InvitationApprover`, then a `PlatformOperator` | `/hangfire` is requested | `403`, then `200` | Integration |
| S14 | 1 | No token | `GET /metrics` | `200` | Integration |
| S15 | 2 | A `PlatformAdmin` | Opens the dashboard and then `/requests` | Sees the Requests link, the list and the Accept/Reject action | E2E |
| S16 | 2 | A `PlatformOperator` | Opens the dashboard and then `/requests` | Sees the Requests link and the list, without the Accept/Reject action | E2E |
| S17 | 2 | An `InvitationApprover` | Opens the dashboard and then `/requests` | Sees the Requests link, the list and the Accept/Reject action | E2E |
| S18 | 2 | A user with no role (`whoami` answers `403`) | Opens the dashboard | Sees the "no access" message and no sidebar links | E2E |

## Tests
Basic coverage, no more.
 - Unit (`SmartInventory.Provisioning.UnitTests`): S1 to S8. S1 and S2 evaluate the policies registered by `AddAuthorizationConfiguration`, not a copy of them.
 - E2E (`tests/provisioning-ui-tests`): S15 to S18. The UI has no unit test runner, so these cover slice 2. Existing specs must pass unchanged.
 - Integration: S9 to S14, written by the developer. `TestAuthHandler` will need a way to choose the role per request.

## Definition of done
- `./scripts/verify.ps1` ends with `All steps that ran passed.`
- No changes in the Application, Infrastructure or Domain projects.
- Lint warnings are listed for the developer's review, not fixed.
- The documents in slice 3 are updated.
- Work on branch `features/0003-implement-authorization-policies`; commit messages prefixed with `0003`.

## Open questions
- None.

Resolved: this feature only protects the Hangfire dashboard with the `CanAccessHangfire` policy. Browser access is left for a later feature.

## Related ADRS or Features
- [Feature 0001 Accept Tenant Requests](0001-accept-tenantrequests.md)
- [Feature 0002 Invite Tenant Owner](0002-invite-tenant-owner.md)
- [ADR 0006 Tenant provisioning](../adr/0006-tenant-provisioning.md) (Entra ID authentication, platform administration role)
- [KNOWN_ISSUES](../KNOWN_ISSUES.md): KI-001, KI-018
