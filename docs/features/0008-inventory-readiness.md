# Feature 0008 Inventory readiness for MCP development

## Status: 
Approved 

## Date: 
2026-12-30

## Context
We want to build a standalone MCP server that calls the Inventory API over HTTP. Its first version will be read-only. The API is not ready for it:

| Gap | Source |
|---|---|
| The policies `AdminOnly`, `Operator` and `Member` exist, but no endpoint uses them: any member of a tenant can delete its products and warehouses | KI-013 |
| No endpoint returns stock. `GetStockByProductIdQuery` is not exposed, returns the row of only one warehouse, and caches it for 5 minutes without clearing it when the stock is reduced | KI-017 and the code |
| Products can be listed by page but not searched | `ProductsController` |
| The product and warehouse lists have no sort order, so pages can repeat or skip items, and the page size has no limit | `GetAllProductsQueryHandler`, `GetAllWarehousesQueryHandler` |
| The application creates only `Admin` memberships (feature 0005), so there is no way to add the `Manager` and `Member` users that the policies are for | `TenantSetupService` |

This feature applies the policies, adds the read endpoints that the MCP server needs, and lets a tenant admin add users to the tenant. The MCP server itself is a later feature.

## Decision

### 1. Every endpoint names a policy

The policies do not change (feature 0005, section 7). Each controller action replaces `[Authorize]` with `[Authorize(Policy = PolicyConstants.X)]`.

| Endpoint | Policy | Roles |
|---|---|---|
| `GET /api/v1/products` | `Member` | Admin, Manager, Member |
| `GET /api/v1/products/{id}` | `Member` | Admin, Manager, Member |
| `POST /api/v1/products` | `Operator` | Admin, Manager |
| `POST /api/v1/products/upload` | `Operator` | Admin, Manager |
| `POST /api/v1/products/upload-url` | `Operator` | Admin, Manager |
| `DELETE /api/v1/products/{id}` | `AdminOnly` | Admin |
| `GET /api/v1/warehouses` | `Member` | Admin, Manager, Member |
| `GET /api/v1/warehouses/{id}` | `Member` | Admin, Manager, Member |
| `POST /api/v1/warehouses` | `AdminOnly` | Admin |
| `DELETE /api/v1/warehouses/{id}` | `AdminOnly` | Admin |
| `POST /api/v1/stocks/reduction` | `Operator` | Admin, Manager |

- The session endpoints and `GET /api/versions` stay anonymous. Health, metrics, Scalar and OpenAPI keep the fallback policy.
- A role without access gets `403`. Authorization runs before `TenantContextMiddleware`, so the policy reads the `tenantrole` claim of the token. This is safe: the middleware then compares the claim with the database and rejects a token whose role is out of date (ADR 0004), before the action runs.
- A unit test fails when a controller action has neither a named policy nor `[AllowAnonymous]`, so a new endpoint cannot be left without a role.

### 2. An admin adds users to the tenant

`POST /api/v1/users`, policy `AdminOnly`, rate limit `WriteOperations`.

Request: `{ name, username, email, password, role }`

| Field | Rules |
|---|---|
| `name` | Required, at most 100 characters |
| `username` | Required, 3 to 100 characters, only letters, numbers, `.`, `-` and `_` |
| `email` | Required, a valid address, at most 100 characters |
| `password` | The shared rule for new passwords: 12 to 128 characters |
| `role` | Required: `Manager` or `Member`, by name |

The rules for `name`, `username` and `password` are those of the tenant setup form (feature 0005).

- **The tenant comes from `ITenantContext.TenantId`**, never from the request. `IAuthDbContext` is not filtered by tenant, so the handler sets it explicitly. A request cannot name a tenant.
- The handler creates the user with `User.CreateActive` and the membership with `TenantMembership.Create`. `UnitOfWorkBehavior` saves both in one transaction. The user can log in immediately with the slug of the tenant.
- **Only `Manager` and `Member` can be assigned.** `Admin` is excluded on purpose in this feature: the only admin of a tenant is the owner created by the tenant setup. `Admin` gets `422`, like an unknown role, with the message "Role must be Manager or Member."
- The role rule lives in the validators, not in the handler, because it depends only on the request: no caller may assign `Admin`, whatever the state of the tenant. `RegisterTenantUserCommandValidator` holds the list of assignable roles, so the rule is part of the Application layer and also applies to a caller that does not use HTTP. The request validator repeats it, as `UpdateTenantRequestStatusCommandValidator` and its request validator do for the statuses.
- The answer is not `401` or `403`: the caller is signed in and may use the endpoint; what is wrong is the value.
- **Only new accounts.** `Username` and `Email` are unique in the whole platform, not per tenant. If either is taken, even by a user of another tenant, the answer is `409` with the name of the property (`username` or `email`) and never its value. The existing account does not change.
- `201` with `{ userId, name, username, email, role }`. There is no `Location` header, because no endpoint returns a user.
- `422` when the request is invalid.
- **The password is never logged or returned.** The command implements `ISensitiveRequest`, and the controller does not log the request.

Code:

- `RegisterTenantUserCommand`, its handler and validator go in `SmartInventory.Application/Features/Users`, and the controller is `UsersController`.
- A new `UserConflictException` is mapped to `409` in the `GlobalExceptionHandler` of the Inventory API.
- The `Password()` rule moves from `SmartInventory.Provisioning.Application/Common/Security` to `SmartInventory.Identity.Abstractions/Security`, next to `Hash`, so both services share one password policy. `Identity.Abstractions` gets a reference to FluentValidation.
- `TenantSetupService` is not reused. It completes a `TenantRequest` and creates the tenant; the only part in common is the two entity factories, which are already shared.

### 3. This changes an ownership rule of ADR 0006

ADR 0006 (section 4) says that Provisioning owns the writes to `TenantMembership` and that the Inventory API only reads it. The new endpoint is an exception, and the ADR is updated in the same commit:

- **Provisioning** keeps the lifecycle of the tenant, its invitations and its first `Admin`.
- **The Inventory API** may add users and their `Manager` or `Member` memberships to the tenant of the caller, for an `Admin` of that tenant.

How Provisioning will manage the managers and members of a tenant is not decided yet. Until it is, the tenant admin is responsible for adding them.

The endpoint cannot live in Provisioning without a bigger change: Provisioning accepts only Entra ID users with a platform role, and a tenant admin is not one. The reasons for the original rule still hold: the endpoint is tenant-scoped, and it adds no platform role and no exception to tenant resolution.

### 4. Product search and paging

`GET /api/v1/products?search=&category=&isActive=&pageNumber=&pageSize=`

- `search`: optional, at most 100 characters. Matches any part of the SKU or the name.
- `category`: optional, by name. An unknown category gets `422`.
- `isActive`: optional. Without it, active and inactive products are returned, as today.
- The filters are combined with AND, and `totalCount` counts the filtered products.

Rules for every paged endpoint, including `GET /warehouses`:

- `pageNumber` is at least 1 and `pageSize` is between 1 and 100. Other values get `422`. The defaults stay at 1 and 20.
- The order is fixed: products by `SKU` and warehouses by `Code`. Both are unique in a tenant.

### 5. Stock queries

All three use the `Member` policy.

| Endpoint | Returns |
|---|---|
| `GET /api/v1/products/{id}/stock` | The product (`productId`, `sku`, `productName`, `unitOfMeasure`), its total on hand, reserved and available, and one row per warehouse with its id, code, name and the same three quantities |
| `GET /api/v1/warehouses/{id}/stock` | Paged, by `SKU`: the product and its three quantities in that warehouse |
| `GET /api/v1/stocks/low` | Paged: products that need to be reordered, with `quantityAvailable`, `minimumStockLevel`, `reorderPoint`, `reorderQuantity` and `isBelowMinimum` |

- An unknown product or warehouse, or one of another tenant, gets `404`. A product without stock gets `200` with zero totals and no rows.
- **A product is low** when it is active, its `ReorderPoint` is greater than 0, and its available quantity in all the warehouses together is less than or equal to `ReorderPoint`. A product with no stock rows has 0 available, so it is included. A `ReorderPoint` of 0 is the default value and means that none was set.
- The low list starts with the largest shortage (`ReorderPoint` minus available), then follows the `SKU`.
- The responses include the SKU, the names and the unit, so that an MCP client does not need one more call per row.
- **Stock is not cached.** It changes with every movement, and an old quantity would lead to wrong answers.
- `GetStockByProductIdQuery`, its handler, `StockDto` and their unit tests are deleted. The new query replaces them.
- Tenant isolation comes from the global query filter. The handlers add no filter by `TenantId`.

### 6. Documents

- **ADR 0006:** the exception in section 3. `docs/architecture/smart-inventory-architecture.md` repeats the ownership rule and lists the queries, so it changes too.
- **`docs/KNOWN_ISSUES.md`:**
  - KI-013 is removed.
  - KI-017 keeps only the product and warehouse updates. It is also corrected: `Warehouse.Update` exists in the domain.
  - KI-025 also covers `POST /users`, which has the same race.
  - New item: the admin chooses the first password of a user and knows it, and the user cannot change it.
- **`CLAUDE.md`:** the Inventory endpoints must name a policy, and the location of the `Password()` rule.

### 7. Add schema responses for all endpoints

The OpenAPI JSON of the Inventory API declared only `200` without a schema for every endpoint, including those that return `201` or `204`. A client generated from it, such as the one of the MCP server, would not know what an endpoint returns.

Each controller action declares its success response with `[ProducesResponseType]`:

| Endpoint | Status | Response |
|---|---|---|
| `GET /api/versions` | `200` | A list of `ApiVersionResponse` |
| `POST /api/v1/auth/session` | `200` | `LoginResponse` |
| `POST /api/v1/auth/refresh-token` | `200` | `LoginResponse` |
| `POST /api/v1/auth/revoke` | `204` | No body |
| `POST /api/v1/users` | `201` | `TenantUserResponse` |
| `GET /api/v1/products` | `200` | `PagedResponse<ProductResponse>` |
| `GET /api/v1/products/{id}` | `200` | `ProductResponse` |
| `GET /api/v1/products/{id}/stock` | `200` | `ProductStockResponse` |
| `POST /api/v1/products` | `201` | `CreatedResourceResponse` |
| `POST /api/v1/products/upload` | `200` | `ProductImageResponse` |
| `POST /api/v1/products/upload-url` | `200` | `ProductUploadUrlResponse` |
| `DELETE /api/v1/products/{id}` | `204` | No body |
| `GET /api/v1/warehouses` | `200` | `PagedResponse<WarehouseResponse>` |
| `GET /api/v1/warehouses/{id}` | `200` | `WarehouseResponse` |
| `GET /api/v1/warehouses/{id}/stock` | `200` | `PagedResponse<WarehouseStockResponse>` |
| `POST /api/v1/warehouses` | `201` | `CreatedResourceResponse` |
| `DELETE /api/v1/warehouses/{id}` | `204` | No body |
| `GET /api/v1/stocks/low` | `200` | `PagedResponse<LowStockResponse>` |
| `POST /api/v1/stocks/reduction` | `204` | No body |

- **The success responses do not change.** Some actions returned anonymous objects, which cannot be named in the attribute. Four new records in `SmartInventory.Contracts/Responses` replace them with the same JSON: `ApiVersionResponse`, `CreatedResourceResponse`, `ProductImageResponse` and `ProductUploadUrlResponse`.
- `ControllerResponseTypesTests` checks the status and the type of every endpoint in the table, and that the new records keep the JSON of the anonymous objects. Its list is written by hand, so a new endpoint must be added to it.

The error responses are declared too, so that the MCP server can tell why a call failed:

| Status | Endpoints | Response |
|---|---|---|
| `400` | All: the tenant slug is not valid. With request fields, also a value that cannot be read, such as `pageNumber=abc` or a `null` in a required field | `ValidationProblemDetails` with request fields, `ProblemDetails` without them |
| `401` | All except `GET /api/versions` and `POST /api/v1/auth/revoke` | `ProblemDetails` |
| `403` | All: the role, the membership or the tenant does not allow it | `ProblemDetails` |
| `404` | All: the tenant of the slug, or the resource, does not exist | `ProblemDetails` |
| `409` | `POST /api/v1/users` | `ProblemDetails` |
| `422` | Those with request fields | `ValidationProblemDetails` |
| `429` | All | `ProblemDetails` |
| `500` | All | `ProblemDetails` |
| `503` | `POST /api/v1/products/upload` and `POST /api/v1/products/upload-url`: the file storage is not available | `ProblemDetails` |

- **`ErrorResponsesConvention` declares them by rule**, so an action does not repeat them. An action uses `[ProducesProblem]` only for the errors that the rule cannot know: the `401` of the session endpoints, the `409` and the `503`.
- **Every error has the same format, `application/problem+json`.** This changes three responses:
  - The `401` of a missing or invalid token and the `403` of a role had no body. `UseStatusCodePages` adds it, also for the other errors without a body, such as the `404` of an unknown route.
  - The `401` of a missing refresh token cookie returned `{ message }`. The text is now in `detail`.
  - The `429` keeps its fields and only changes its content type, like the errors of `GlobalExceptionHandler`.
- Three fields are in the JSON but not in its schema: `errorCode` in the tenant errors, `field` in the `409` and `retryAfterSeconds` in the `429`. A `403` without `errorCode` means that the role is not enough.
- `ErrorResponsesTests` checks the errors of every endpoint and the body of the `429`. The bodies of the `401` and the `403` come from the pipeline, so only an integration test can check them.
- The OpenAPI JSON is generated again and committed with this change.

### Fix outside the scope of this feature

The username rule of the tenant setup form (feature 0005) ended its pattern with `$`, which in .NET also matches before a final newline, so an owner could register `john.doe\n`. `POST /users` uses `\z`, which matches only at the end of the text. The review of this feature found the difference, and both validators of the form (`TenantSetupRequestValidator` and `TenantSetupCommandValidator`) now use `\z` too, so the two services accept the same usernames.

The slug of a tenant request had the same problem, and `CreateTenantRequestValidator` now uses `\z` as well. A tenant with the slug `acme\n` could not be used, because no subdomain or header can carry a newline.

Both fixes go in their own commit.

### Alternatives considered

- **Add the users from the Provisioning API.** Rejected: see section 3.
- **Invite the user by email, so that they choose their password.** It is the better flow, but no email is sent today (KI-006). It can replace the password in the request later.
- **Add an existing account to the tenant when the email is taken.** Rejected: an admin could add any person of the platform without their consent. Feature 0006 asks for the password of the account for the same reason. It needs an invitation that the user accepts.
- **Reject the `Admin` role in the handler.** It would fit a rule that needs the database or the caller, such as a limit of users per tenant. This one does not, and a validator reports it together with the other invalid fields.
- **Create the test users only with seeds.** Rejected: it does not give tenants a way to add users.

### Out of scope

- The MCP server and its remote sign-in.
- Stock receipts, movement history, and the product and warehouse updates. The later feature that adds them also covers KI-014, KI-015 and KI-016.
- Adding another `Admin` to a tenant. Until a later feature allows it, nobody can add users to a tenant whose owner loses access to their account.
- Listing, deactivating or removing the users of a tenant, and changing their role.
- An endpoint for users to change their own password, and password recovery. A future UI is expected to generate a random first password and email the user to change it, which needs that endpoint and a real email sender (KI-006).
- Hiding the links to actions that the role cannot use. `ProductResponse` and `WarehouseResponse` still list the delete and create links for every role.
- **What a `409` reveals.** It tells an admin that a username or an email has an account somewhere in the platform. This is accepted: only an authenticated admin can see it, and the write rate limit applies.

## Implementation slices

1. **Role policies**: the table of section 1 and the test that covers every action; `CLAUDE.md`. Removes KI-013.
2. **Add users to the tenant**: the `Password()` rule moved to `SmartInventory.Identity.Abstractions`; the command, the endpoint and the `409`; ADR 0006, the architecture document, `CLAUDE.md` and `KNOWN_ISSUES.md`.
3. **Search and paging**: the product filters, the paging rules and the fixed order.
4. **Stock queries**: the three endpoints; the old query is deleted; KI-017 and the architecture document.

There is no database migration. Provisioning changes only in the `using` of the password rule and in the username and slug patterns (see "Fix outside the scope of this feature"), so its OpenAPI JSON and the generated client stay the same. The OpenAPI JSON of the Inventory API changes and is committed with slices 2, 3 and 4.

## Acceptance criteria
Each slice ends with everything building and its tests passing.

- [ ] A `Member` can read products, warehouses and stock, and gets `403` on every write.
- [ ] A `Manager` can create products and reduce stock, and gets `403` when deleting a product, managing warehouses or adding users.
- [ ] A user added by an admin can log in to that tenant with the role that was chosen, and cannot log in to another tenant.
- [ ] No request can create an `Admin`.
- [ ] No request can add a user to a tenant other than the one of the caller.
- [ ] The password of a new user appears in no log and in no response.
- [ ] A product can be found by part of its SKU or name.
- [ ] The stock of a product shows every warehouse that holds it, and changes immediately after a reduction.
- [ ] The low stock list includes a product that has no stock at all.

## Testing scenarios
One row per behaviour, written as Given/When/Then. **Level** says where the scenario is tested:
- `Unit`: written with the slice (mandatory).
- `Integration`: written by the developer after the slices are done; the AI does not add integration tests unless told to.
- `E2E`: Playwright, only when the feature asks for it.

| # | Slice | Given | When | Then | Level |
|---|---|---|---|---|---|
| S1 | 1 | Every action of the Inventory controllers | Its attributes are read | It has a named policy or `[AllowAnonymous]` | Unit |
| S2 | 1 | Each endpoint of the table in section 1 | Its policy is read | It is the one in the table | Unit |
| S3 | 1 | A `Member` | They create a product, reduce stock or delete a product | `403`, and nothing changes | Integration |
| S4 | 1 | A `Manager` | They create a product, and then delete it | `201`, and then `403` | Integration |
| S5 | 2 | An admin of tenant A and a free username and email | The command is handled with `Manager` and with `Member` | An active user and an active membership in A with that role are added, and the password is stored as a hash | Unit |
| S6 | 2 | A username or an email that is taken | The command is handled | `UserConflictException` with the name of the property and not its value, and nothing is added | Unit |
| S7 | 2 | A missing field, a short password, an invalid email or username, an unknown role, or the `Admin` role | The request and the command are validated | A validation error for that field | Unit |
| S8 | 2 | The command | `LoggingBehavior` runs | The log contains the command name and not the password | Unit |
| S9 | 2 | A `UserConflictException` | `GlobalExceptionHandler` runs | `409` with the name of the property | Unit |
| S10 | 2 | An admin of tenant A | They add a `Member`, who logs in with the slug of A | `201`, and then a token whose `tenantrole` is `Member` | Integration |
| S11 | 2 | The user of S10 | They log in with the slug of tenant B | `403 tenant_access_denied` | Integration |
| S12 | 2 | An email that belongs to a user of tenant B | An admin of A adds a user with it | `409`, and the user of B has no membership in A | Integration |
| S13 | 3 | Products with different SKUs, names, categories and states | The query is handled with each filter, and with all of them | Only the matching products are returned, and `totalCount` counts them | Unit |
| S14 | 3 | Products added in any order | Two consecutive pages are read | They follow the `SKU`, and no product is repeated or missing | Unit |
| S15 | 3 | A page number of 0, a page size of 0 or 101, a search of 101 characters or an unknown category | The request is validated | A validation error for that field | Unit |
| S16 | 4 | A product with stock in two warehouses | Its stock is read | Two rows and the correct totals | Unit |
| S17 | 4 | A product without stock, and an unknown product | Their stock is read | Zero totals and no rows; `EntityNotFoundException` | Unit |
| S18 | 4 | A warehouse with stock, and an unknown warehouse | Their stock is read | Its products by `SKU`; `EntityNotFoundException` | Unit |
| S19 | 4 | Products above, at and below their reorder point, one split between two warehouses, one without stock, one inactive and one with a reorder point of 0 | The low stock is read | Only the active ones at or below their point, counting all the warehouses, with the largest shortage first | Unit |
| S20 | 4 | A product with stock in two warehouses | One is reduced, and its stock is read again | The new quantity is returned | Integration |
| S21 | 4 | Products with low stock in tenants A and B | A user of A reads each stock endpoint | Only the data of A is returned, and the ids of B get `404` | Integration |
| S22 | 4 | Seeded products and stock | The low stock is read from SQL Server | The same result as S19 | Integration |

## Tests
- Unit: in `tests/SmartInventory.UnitTests`. The Provisioning unit tests must still pass after the password rule moves.
- Integration: S3, S4, S10–S12 and S20–S22 are written by the developer after the slices.
- **S22 proves that the low stock query works in SQL Server.** The unit tests run it in memory, so they do not show whether EF Core can translate the grouping.
- S3 and S4 need a `Manager` and a `Member`, but `TestAuthHandler` always signs in the legacy user as `Admin`. It needs a way to choose the user and the role, and that user needs a membership with the same role, because `TenantContextMiddleware` compares the claim with the database.
- The existing integration tests run as `Admin`, which every policy accepts, so they should pass without changes.

## Definition of done
 - `./scripts/verify.ps1` ends with `All steps that ran passed.`
 - The existing integration tests pass without changes.
 - ADR 0006 is updated.
 - KI-013 is removed from `docs/KNOWN_ISSUES.md`, KI-017 and KI-025 are updated, and the gap of the first password is added.
 - Work on branch `features/0008-inventory-readiness`; commit messages prefixed with `0008`.

## Open questions

None. Answered on 2026-12-30:

- Can the Inventory API write users and memberships of the caller's tenant, as an exception to ADR 0006?
Answer: yes, but only with the `Manager` and `Member` roles. The tenant admin is responsible for adding them until it is decided how Provisioning will handle them.
- Can the admin choose the first password of the user until invitations by email exist?
Answer: yes, recorded as a known gap. An endpoint to change the password is out of scope.
- Is an email that already has an account rejected with `409`, even if the account belongs to another tenant?
Answer: yes. Adding an existing account needs the consent of its owner, and how the members of a tenant will be managed is not decided yet.

## Related ADRS or Features
- ADR 0002: Multi-Tenant Isolation Model
- ADR 0004: Tenant resolution
- ADR 0005: Tenant isolation
- ADR 0006: Tenant provisioning (changed by this feature)
- Feature 0005 Tenant Setup Form (the policies and the rules for new users)
- Feature 0006 Tenant Setup for Existing Owners (why an existing account needs its password)
- Feature 0007 Inventory Session Hardening
