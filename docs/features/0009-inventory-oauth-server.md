# Feature 0009 OAuth server for the Inventory API

## Status: 
Proposed (draft)

## Date: 
2026-12-30

## Context
A remote MCP server needs its users to sign in with OAuth 2.1: the MCP client opens a browser, the user signs in, and the client receives a token. The Inventory API cannot offer that:

| Gap | Where |
|---|---|
| Login takes a username and a password in a request and returns a token. There is no sign-in page, no authorization code and no PKCE | `SessionsController` |
| Tokens are signed with a shared secret, so any service that can validate a token can also create one | `JwtTokenService` |
| Every token has the same audience, so a token cannot be limited to one service | `JwtSettings` |
| A token gives everything that the role of the user allows. It cannot be limited to reading | `JwtTokenService` |

The MCP specification also forbids an MCP server to pass the token it receives on to another API. The MCP server therefore needs a way to get its own token for the Inventory API, for the same user.

This feature adds an OAuth server that uses the existing users, and makes the Inventory API accept its tokens. The MCP server itself is a later feature.

It depends on feature 0008, which gives every endpoint a role policy.

## Decision

### 1. OpenIddict, in a new application of ours

OpenIddict is a set of NuGet packages, not a finished product or a container. We write a small ASP.NET Core application, `src/Inventory/SmartInventory.AuthServer`, that uses it.

| OpenIddict provides | We write |
|---|---|
| The OAuth protocol: PKCE, codes, tokens, refresh, token exchange, discovery documents | The sign-in and consent pages (Razor Pages) |
| The storage of clients, authorizations and tokens, with EF Core | The check of the password, the tenant and the role |
| The validation of clients, redirect addresses, scopes and resources | The configuration, the clients and the certificates |

- Version: the latest stable 7.x (7.10.1 today). 8.0 is still in preview.
- It is a separate process because it has another kind of traffic (browser pages and cookies) and holds the signing keys. It can be deployed and restarted without the API.
- The project is part of `SmartInventoryManagement.slnx`. The folder is already covered by `verify.ps1` and by the path filters of the Inventory workflow.
- `Program` is declared inside the namespace of the project. A global `Program`, like the one of the API, would clash with it in a test project that references both.

### 2. It reads the users from the database

The server connects to `SmartInventoryDb` and does not call the Inventory API.

| Data | Access | Through |
|---|---|---|
| `Auth.Users`, `Auth.Tenants`, `Auth.TenantMemberships` | Read only | `IAuthDbContext`, from `SmartInventory.Identity.Infrastructure` |
| The four OpenIddict tables, in a new `OAuth` schema | Read and write | A new `OAuthDbContext`, inside the new project |

- There is no second copy of the users, and no endpoint of the API has to receive passwords from another service or expose user data.
- `OAuthDbContext` is separate from `AuthDbContext`, so the Inventory and Provisioning services do not know the OpenIddict tables and need no migration. It has its own migrations, applied at startup in `Development`, as in the other services.
- An hourly background service deletes the old tokens and authorizations with the `PruneAsync` methods of OpenIddict. The Quartz integration of OpenIddict is not used, because Quartz.NET was removed from the solution (ADR 0006, section 7).

### 3. One password check for both sign-ins

`LoginCommandHandler` and the sign-in page must accept exactly the same users. The check moves to an `ICredentialVerifier` in `SmartInventory.Identity.Abstractions`, implemented in `SmartInventory.Identity.Infrastructure` and used by both. It returns the user, or nothing when the username is unknown, the password is wrong or the user is inactive.

- When the username is unknown it verifies the password against a fixed hash, so that the time of the answer does not reveal which usernames exist. This fixes KI-029, which matters more once there is a public sign-in page.
- `AddIdentityInfrastructure` registers the verifier and, if it is missing, the `IPasswordHasher<User>` it needs, because the other services also call that method.
- The behaviour of `POST /auth/session` does not change.
- The tenant setup of Provisioning (feature 0006) keeps its own check: it looks the owner up by email, and only with a valid invitation.

### 4. Signing in

1. The MCP client sends the browser to `/connect/authorize` with its client id, a PKCE challenge, the scope and the `resource` it wants to use.
2. The user signs in with their username and password. The error is the same for an unknown username, a wrong password and an inactive user.
3. The consent page shows the name of the client, the address that will receive the result, what the client will be able to do, and **the active tenants of the user**. The user chooses one and accepts or rejects.
4. The client exchanges the code for a token at `/connect/token`.

Rules:

- **The user chooses the tenant from their own memberships**, after the password is verified. The server checks again that the chosen tenant is one of them. This follows the rule of ADR 0004: a value from the client can be rejected, never obeyed. The user does not have to know the slug, and nobody can use the page to find out which tenants exist.
- **The choice is the responsibility of the user.** The server does not warn them if their role in that tenant is too low for what they want to do; the API answers `403`.
- With one membership, the page shows it without a choice. With none, the user sees an error and no code is issued.
- An authorization is for one tenant. To use another one, the user connects again.
- **Consent is asked every time.** Any program on the computer of the user can present the client id of a public client, so an earlier consent does not prove who is asking now.
- The session cookie is `HttpOnly`, `Secure` and `SameSite=Lax`, and lasts 30 minutes. The forms use antiforgery tokens, the pages cannot be shown inside a frame, and the return address must be local.
- The sign-in form has the same limit per IP address as `POST /auth/session`.

### 5. Tokens

| Token | Given to | Audience | Lifetime |
|---|---|---|---|
| Authorization code | MCP client | – | 5 minutes, one use |
| Access token | MCP client | The MCP server | 15 minutes |
| Refresh token | MCP client, if it asks for `offline_access` | – | 7 days, replaced on each use |
| Exchanged access token | MCP server | The Inventory API | 5 minutes |

- The claims are the ones that the API already uses: `sub` (user id), `name` (username), `tenantid` and `tenantrole`.
- **The database is read every time a token is issued:** sign-in, refresh and exchange. An inactive user, an inactive membership or a tenant that is not `Active` gets `invalid_grant`. The role comes from the database, not from the previous token, so a role change reaches the next token.
- When a refresh token that was already used is presented again, OpenIddict revokes the tokens of that authorization. It accepts it again only during the first 30 seconds, its default value, so that two simultaneous requests of the same client do not close the session.
- The APIs do not ask the server whether an access token was revoked, so one that was already issued works until it expires. This is why they are short. A deactivated user is still stopped at once, because the API checks the membership on every request.
- Access tokens are signed but not encrypted. The Inventory API can then validate them with the standard `AddJwtBearer` and the public key. They contain ids, the username and the role, and no secrets.

### 6. The MCP server exchanges the token

The MCP server sends the token it received to `/connect/token`, with the token exchange grant (RFC 8693) and its own client secret. It receives a token for the Inventory API with the same user, tenant and scope.

- **The client id of the MCP server is its resource address.** OpenIddict accepts an exchange only when the caller is the client or the audience of the original token. The MCP server is the audience, so its client id must be the same value.
- Only the client of the MCP server can use this grant.
- An exchange can only reduce the access: the new token never has a scope that the original did not have. OpenIddict checks this for a refresh but not for an exchange, so our handler does it and answers `invalid_scope`.

### 7. Clients

Clients are registered in the configuration (`OAuthClients`), and the server creates or updates them when it starts. A client that is removed from the configuration is deleted, together with its tokens.

| Client | Type | Can use |
|---|---|---|
| `claude-code` | Public, without a secret. Redirects to `http://localhost/callback`, on any port | Authorization code with PKCE, refresh; only for the MCP server |
| The MCP server | Confidential. The secret comes from an environment variable | Token exchange; only for the Inventory API |

- PKCE with `S256` is required for every client.
- A client cannot register itself. OpenIddict does not implement the two methods for that yet (client ID metadata documents and dynamic registration). The person who connects Claude Code gives it the client id: `claude mcp add --client-id claude-code`.

### 8. The Inventory API accepts a second kind of token

A new authentication scheme, `OAuth`, is added next to the existing one:

- It validates the issuer, the audience, the lifetime and the signature. It downloads the public keys from the server.
- **Only the three role policies accept it.** The fallback policy does not, so these tokens cannot open the Hangfire dashboard (KI-018), the metrics or the health endpoints.
- `TenantContextMiddleware` does not change. It runs after authorization and checks the membership, the role and the tenant in the database on every request, whatever the kind of token.

**These tokens can only read.** There is one scope, `inventory.read`:

| Policy | Custom JWT | Token of the OAuth server |
|---|---|---|
| `Member` | The role | The role and `inventory.read` |
| `Operator`, `AdminOnly` | The role | The role and `inventory.write`, which does not exist yet, so always `403` |

This works because feature 0008 uses `Member` for every read and the other two policies for every write. An admin who connects an assistant does not give it the permission to delete products.

Details:

- The policies read the name of the existing scheme from `AuthenticationOptions` instead of writing it. The integration tests replace the default scheme, and a fixed name would break all of them.
- The scheme ignores a token of another issuer before it downloads any key, so the requests with the custom JWT do not depend on the new server.
- The tokens are recognised by the scheme that validated them, not by the presence of a `scope` claim: a token of the OAuth server without a scope must be rejected, not treated as a custom JWT.
- Settings: `OAuth:Issuer`, `OAuth:Audience`, and `OAuth:MetadataAddress` for containers, where the address inside the network is not the public one. Without an issuer the scheme is not registered, and the API works as today.

### 9. Two ways to sign in, for now

The API accepts two kinds of token, but both come from the same users, the same password check and the same tenant checks.

The aim is to have only one. When there is an Inventory UI, it can sign in through this server, and then `POST /auth/session`, the refresh token cookie and the shared secret can be removed. That is a later feature. ADR 0007 records it, so that the second way does not become permanent by accident.

### 10. Certificates, addresses and containers

- **Certificates:** two, one for signing and one for encryption (codes and refresh tokens are still encrypted). In `Development` OpenIddict creates them. In any other environment they are read from files whose path and password come from the environment, and the server does not start without them.
- **HTTPS:** required, also locally, with the development certificate of ASP.NET Core. The issuer is a setting, not the address of the request.
- **Container:** a `Dockerfile`, a line in `build-images.ps1` and a service in `docker-compose-services.yml`.
- `GET /health` is public and checks the database.

### 11. Documents

- **ADR 0007 (new):** OpenIddict, the two issuers and the plan to remove the custom JWT. It extends ADR 0004, whose section 2 describes only the tokens of `JwtTokenService`.
- **ADR 0006:** a note. The Inventory API no longer uses only its custom JWT; Provisioning keeps Entra ID.
- **`docs/architecture/smart-inventory-architecture.md`:** the new service and the sign-in flow.
- **`docs/KNOWN_ISSUES.md`:** KI-029 is removed. KI-026 (all clients share one limit behind a proxy) also covers this server. New item: clients cannot register themselves.
- **`CLAUDE.md`:** the new service, its migrations command and the rule for scopes.

### Alternatives considered

- **Entra ID, with two authentication modes in the API.** Rejected: the users and their memberships are in our database. Every user would need a second identity linked to the first, Entra tokens do not carry the tenant or its role, and the API would still have two issuers with two user stores.
- **Entra External ID.** Rejected for now: it is managed and made for customers, but the users would have to be migrated or linked, and it makes a cloud service a requirement for local development.
- **Keycloak.** Rejected: one more product to run, with its own user store. Its own guide marks its support for the recent versions of the MCP specification as experimental.
- **API keys or personal access tokens.** Rejected for a remote server: they are not the sign-in that MCP clients implement, and the MCP server would have to pass them on.
- **OpenIddict inside the Inventory API.** Less to deploy, but it mixes browser pages and cookies with a tenant-scoped API whose middleware expects a tenant in every request.
- **Verify the password through the Inventory API.** Rejected: see section 2.
- **Type the slug of the tenant in the sign-in form**, as the header of `POST /auth/session` does. Rejected: see section 4.

### Out of scope

- The MCP server, including the metadata document that tells clients where this server is.
- Removing the custom JWT (section 9).
- Writing through MCP (`inventory.write`).
- A page to see and revoke the connected clients. Until then, deactivating the user or the membership stops the access.
- Password recovery, a second factor, and locking an account after several failures.
- Signing in to Provisioning, which keeps Entra ID.
- The deployment in Azure: the Inventory API is not deployed either (feature 0004). That feature also has to give the server a database user that can only read the `Auth` schema, and shared storage for the keys that protect the cookies.

## Implementation slices

1. **ADR 0007 and the password check**: the ADR and the note in ADR 0006; `ICredentialVerifier`, used by `LoginCommandHandler`. Removes KI-029.
2. **The server**: the project, `OAuthDbContext` and its first migration, the OpenIddict configuration, the certificates, the clients, the cleanup, `/health` and the container.
3. **Sign-in and consent**: the pages, the tenant choice, the authorization code and the refresh.
4. **Token exchange**: the grant for the MCP server.
5. **The Inventory API**: the `OAuth` scheme, the scopes in the policies, the settings, and the remaining documents.

There is a new migration in the new project and none in the existing contexts. Provisioning does not change.

## Acceptance criteria
Each slice ends with everything building and its tests passing.

- [ ] A user can sign in with the account they already have, and the token is for the tenant they chose.
- [ ] A user cannot get a token for a tenant where they have no active membership.
- [ ] A token issued for the MCP server is rejected by the Inventory API.
- [ ] The MCP server can exchange that token for one that the API accepts, for the same user, tenant and role.
- [ ] A token of the OAuth server cannot write, even for an `Admin`, and cannot open the Hangfire dashboard.
- [ ] An inactive user cannot sign in, refresh or exchange a token.
- [ ] `POST /auth/session` and the custom JWT work as before, also when the OAuth server is stopped.
- [ ] No password, code, token or client secret appears in the logs.

## Testing scenarios
One row per behaviour, written as Given/When/Then. **Level** says where the scenario is tested:
- `Unit`: written with the slice (mandatory).
- `Integration`: written by the developer after the slices are done; the AI does not add integration tests unless told to.
- `E2E`: Playwright, only when the feature asks for it.

| # | Slice | Given | When | Then | Level |
|---|---|---|---|---|---|
| S1 | 1 | An active user | The right password, a wrong password, an unknown username, and the right password of an inactive user are verified | The user, and then nothing in the other three cases | Unit |
| S2 | 1 | An unknown username | The credentials are verified | A password hash is verified anyway | Unit |
| S3 | 1 | The existing login tests | They run with the new verifier | They pass with the same responses | Unit |
| S4 | 2 | A configuration with a new, a changed and a removed client | The server starts | The client is created, updated or deleted | Unit |
| S5 | 2 | An environment other than `Development`, without certificates | The server starts | It fails, and the message names the missing setting | Unit |
| S6 | 2 | The running server | The discovery document is read | It announces `S256`, the token exchange grant and the `inventory.read` scope | Integration |
| S7 | 3 | A user with two active memberships, an inactive one, and one in a suspended tenant | The consent page is prepared | It offers the two active ones | Unit |
| S8 | 3 | A tenant that is not among the memberships of the user | The consent is submitted with it | It is rejected, and no code is issued | Unit |
| S9 | 3 | A user with a valid session | The claims of the token are built | `sub`, `name`, `tenantid` and `tenantrole` come from the database | Unit |
| S10 | 3 | A refresh for an inactive user, an inactive membership or a suspended tenant | It is handled | `invalid_grant` | Unit |
| S11 | 3 | A membership whose role changed | The token is refreshed | The new token has the new role | Unit |
| S12 | 3 | The client `claude-code` | It completes the flow with PKCE | A token whose audience is the MCP server | Integration |
| S13 | 3 | A request without PKCE, with another redirect address, or for the Inventory API | `claude-code` sends it | It is rejected | Integration |
| S14 | 3 | A refresh token used more than 30 seconds ago | It is used again | `invalid_grant`, and the newest refresh token stops working too | Integration |
| S15 | 4 | The cases of S10, and a scope that the original token does not have | They are applied to an exchange | `invalid_grant`, and `invalid_scope` for the scope | Unit |
| S16 | 4 | A token for the MCP server | The MCP server exchanges it | A token for the Inventory API, with the same user, tenant and scope | Integration |
| S17 | 4 | The same token | `claude-code` tries to exchange it | It is rejected | Integration |
| S18 | 5 | Tokens of the OAuth server with and without `inventory.read`, for each role | Each policy is evaluated | Only `Member` accepts, and only with the scope | Unit |
| S19 | 5 | A custom JWT without a scope, for each role | Each policy is evaluated | The same results as before | Unit |
| S20 | 5 | A custom JWT | The `OAuth` scheme receives it | It is ignored, and no key is downloaded | Unit |
| S21 | 5 | An exchanged token of a `Member` | It reads the products | `200`, with the data of their tenant only | Integration |
| S22 | 5 | An exchanged token of an `Admin` | It deletes a product, and opens `/hangfire` | `403`, and then `401` | Integration |
| S23 | 5 | A token whose audience is the MCP server | It reads the products | `401` | Integration |
| S24 | 5 | An exchanged token whose user is then deactivated | It reads the products | `403 tenant_access_denied` | Integration |

## Tests
- Unit: in `tests/SmartInventory.UnitTests`, which gets a reference to the new project.
- Integration: S6, S12–S14, S16, S17 and S21–S24 are written by the developer after the slices. They need a second `WebApplicationFactory` for the new server, and the API of S21–S24 must keep its real authentication instead of `TestAuthHandler`.
- By hand, after slice 5: complete the flow in a browser, exchange the token and call `GET /api/v1/products`. The full test with Claude Code needs the MCP server, so it belongs to that feature.
- The existing integration tests do not set `OAuth:Issuer`, so the new scheme is not registered and they should pass without changes.

## Definition of done
 - `./scripts/verify.ps1` ends with `All steps that ran passed.`
 - The existing integration tests pass without changes.
 - ADR 0007 is accepted and ADR 0006 has its note.
 - KI-029 is removed from `docs/KNOWN_ISSUES.md`, and the new gap is added.
 - Work on branch `features/0009-inventory-oauth-server`; commit messages prefixed with `0009`.

## Open questions

To decide before the implementation starts:

1. What does the user see when they choose a tenant where they cannot do what they need?
Choosing the tenant is the responsibility of the user, and the server does not warn them. The cases known today:

| Case | What happens with this draft |
|---|---|
| The membership is inactive, or the tenant is not `Active` | It is not in the list |
| The role is too low for the request | It cannot happen while the tokens are read-only: the three roles can read everything. It will matter when there is `inventory.write` |
| The membership, the tenant or the role changes after the choice | The API answers `403` to the token that was already issued. The next refresh or exchange answers `invalid_grant`, or gives a token with the new role |

What is missing is how the MCP server and the client explain these answers to the user, and whether the consent page shows the role next to each tenant.

Answered on 2026-12-30:

- How does the user choose the tenant?
Answer: the server shows their own tenants after the password is verified, and they choose one (section 4). They do not type the slug.
- Are the tokens of this server read-only, also for an `Admin`?
Answer: yes, with only `inventory.read` (section 8). Writing needs a decision of its own when the MCP server gets write tools.
- Is the consent asked every time a client connects?
Answer: yes (section 4). A refresh does not ask again, so a client that is used at least once every 7 days asks only the first time.

## Related ADRS or Features
- ADR 0004: Tenant resolution
- ADR 0006: Tenant provisioning (gets a note)
- ADR 0007: Inventory OAuth server (written in slice 1)
- Feature 0007 Inventory Session Hardening (the rules for refresh tokens)
- Feature 0008 Inventory readiness for MCP development (the role policies; must be finished first)
- [MCP specification: authorization](https://modelcontextprotocol.io/specification/2026-07-28/basic/authorization)
- [OpenIddict documentation](https://documentation.openiddict.com)
