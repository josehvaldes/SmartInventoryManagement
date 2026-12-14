# Feature 0002 Invite Tenant Owner

## Status: 
Proposed

## Date: 2026/12/10

## Context
After the operator accepts a tenant request, a Hangfire job must be triggered to send an invitation email to the TenantRequest owner's email. The email contains the activation URL with an activation code, the expiration date, and the policies and conditions.

The user must be able to open the activation URL. The URL points straight to the provisioning UI; the UI then posts the acceptance to the API, which changes the request status to `Provisioning`. Accepting must be idempotent: accepting again an invitation that is already accepted succeeds without changing anything, and the UI shows the provisioning landing page again.

When the user opens the link after the invitation expired, the acceptance is skipped and the tenant request is marked `Expired` (lazy expiration). Invitations that are never opened stay `Invited` ("zombie" invitations); a cleanup job may mark them `Expired` later, out of scope for this feature.

## Decision

### 1. Domain (`SmartInventory.Domain.Identity`)

- Remove `InvitationCode` from `TenantRequest`: the property, `GenerateInvitationCode()`, its assignment in `Accept()`, its copy in `Clone()`, and its mapping in `TenantRequestConfiguration`.
- Status naming: the `TenantRequestStatus` enum already has `Expired`; "timeout" in ADR 0006 means `Expired`. No enum change.
- Add a `TenantInvitation` entity following the domain style (private setters, private constructor, static `Create`, behavior in methods):
	- `Guid Id`
	- `Guid TenantRequestId` (foreign key to `TenantRequest.Id`)
	- `string InvitationCodeHash` (SHA-256 of the invitation code)
	- `DateTime ExpiresAt`
	- `DateTime? AcceptedAt`
	- `DateTime? RevokedAt` (no revoke flow in this feature)
	- `DateTime CreatedAt`
	- `static TenantInvitation Create(Guid tenantRequestId, string invitationCodeHash, DateTime utcNow, TimeSpan timeToLive)`
	- `void Accept(DateTime utcNow)`: sets `AcceptedAt`; no-op if already accepted; throws a domain exception if expired or revoked.
	- State checks:
	```csharp
	public bool IsExpired(DateTime utcNow) => utcNow >= ExpiresAt;
	public bool IsAccepted => AcceptedAt.HasValue;
	public bool IsRevoked => RevokedAt.HasValue;
	```
- A request has at most one invitation: `TenantRequest` gets a `TenantInvitation? Invitation` navigation (one-to-one).
- Invitations are created through the request, so the rule stays in the domain: `TenantRequest.CreateInvitation(string invitationCodeHash, DateTime utcNow, TimeSpan timeToLive)` throws `InvalidInvitationStateException` if the request is not `Invited` or already has an invitation.
- `InvalidInvitationStateException` (new, `SmartInventory.Domain.Exceptions`) is also thrown by `TenantInvitation.Accept` on an expired or revoked invitation and by `AcceptInvitation` when there is no invitation. Map it to `409` in `GlobalExceptionHandler` (slice 3).
- The acceptance rules live in the domain, not in the handler. `TenantRequest` gets:
	```csharp
	public InvitationAcceptanceResult AcceptInvitation(DateTime utcNow)
	```
	returning `Accepted`, `AlreadyAccepted`, `Expired` or `Revoked`:
	- invitation already accepted and status `Provisioning` or `Completed` → `AlreadyAccepted`, no change (idempotent);
	- status already `Expired` → `Expired`, no change;
	- invitation revoked → `Revoked`, no change;
	- invitation expired → status `Invited → Expired`, returns `Expired`;
	- otherwise → `Invitation.Accept(utcNow)`, status `Invited → Provisioning`, returns `Accepted`.
	
	The `Provisioning` and `Expired` transitions go through private methods dispatched by `UpdateStatus`, like `Accept`/`Reject`. The transition table is unchanged.
- `InvitationAcceptanceResult` is a new enum in `SmartInventory.Domain.Enums`.

### 2. Persistence (`SmartInventory.Identity.*`)

- `IAuthDbContext` and `AuthDbContext`: add `DbSet<TenantInvitation> TenantInvitations`.
- `TenantInvitationConfiguration` (implements `AuthDbContext.IAuthConfiguration`), table `Auth.TenantInvitations`:
	- unique index on `InvitationCodeHash` (lookup by code);
	- unique index on `TenantRequestId` (one invitation per request, also guards against concurrent job runs);
	- `InvitationCodeHash` required, max length 64 (SHA-256 upper-case hex);
	- `CreatedAt` default `SYSUTCDATETIME()`;
	- relationship configured from `TenantRequest.Invitation`, cascade delete.
- One EF migration on `AuthDbContext` that adds the table and drops `TenantRequests.InvitationCode`.

### 3. Security helper (`SmartInventory.Provisioning.Application/Common/Security/Hash.cs`)

```csharp
using System.Security.Cryptography;
using System.Text;

namespace SmartInventory.Provisioning.Application.Common.Security;

public static class Hash
{
    // Upper-case hex. Always hash with this method, both when storing and when looking up a code.
    public static string ComputeSha256Hash(string rawData)
    {
        byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawData));
        return Convert.ToHexString(hashBytes);
    }
}
```

The invitation code is generated by `InvitationCode.Generate()` (`Common/Security/InvitationCode.cs`): `RandomNumberGenerator.GetBytes(32)` encoded with `Base64Url` (URL-safe, no padding). A plain SHA-256 without salt is fine because the code is random and high-entropy. The raw code is never stored or logged except by `FakeEmailSender` (see 6).

### 4. Settings (`SmartInventory.Provisioning.Jobs`)

`TenantInvitationSettings` in `SmartInventory.Provisioning.Jobs/Settings`, bound to the `TenantInvitation` section:

```json
"TenantInvitation": {
  "TimeToLiveDays": 7,
  "RedirectUrl": "http://localhost:5173"
}
```

- `SectionName = "TenantInvitation"`, `int TimeToLiveDays`, `string RedirectUrl`.
- `RedirectUrl` is the base URL of the provisioning UI (the frontend), not of the API.
- `AddProvisioningJobs` binds it with `AddOptions<TenantInvitationSettings>()` and validates it on start (`TimeToLiveDays > 0`, `RedirectUrl` an absolute URL); consumers take `IOptions<TenantInvitationSettings>` in the constructor.
- The job reads the clock through `TimeProvider` (`TimeProvider.System`, registered by `AddProvisioningJobs`) so tests can fix the time.
- The section goes in **both** the API's and the worker's `appsettings.json`: the job runs in the worker.

### 5. Event handler and job

- `TenantRequestInvitedEventHandler` enqueues `IInviteTenantRequestJob` with the **TenantRequestId** (`jobScheduler.EnqueueJob<IInviteTenantRequestJob>(tenantRequest.Id)`). It must not create the invitation: domain events are published after `SaveChangesAsync`, so anything it adds is never saved.
- `IInviteTenantRequestJob : IJob` in `Application/Common/Jobs`, with `QueueName => JobQueues.Notifications`.
- `InviteTenantRequestJob` in `SmartInventory.Provisioning.Jobs`. `ExecuteAsync(Guid tenantRequestId)`:
	1. Load the `TenantRequest` with its `Invitation`. Not found → log warning, return.
	2. Status is not `Invited` → log, return.
	3. An invitation already exists → log, return (retries skip).
	4. Generate the code, hash it, `tenantRequest.CreateInvitation(hash, utcNow, TimeSpan.FromDays(settings.TimeToLiveDays))`, and add the returned invitation to `TenantInvitations`.
	5. Build the activation URL `{RedirectUrl}/provisioning?code={code}` (straight to the UI; the code is URL-safe) and the message with `IEmailGenerator`.
	6. Send with `IEmailSender`.
	7. `SaveChangesAsync` (jobs don't run through the MediatR unit-of-work behavior).
	
	Send-then-save is deliberate: if saving fails after the email went out, the retry sends a new, valid email and the first link is dead. Save-then-send would make a failed send permanent, because the retry skips at step 3.
- Worker: `SmartInventory.Provisioning.Worker/DependencyInjection.cs` registers jobs by hand (`AddScoped<IProvisionTenantRequestJob, ...>`). Replace that with `services.AddProvisioningJobs(config)` so the worker gets the new job, its dependencies and the settings.

### 6. Email

Interfaces in `SmartInventory.Provisioning.Application/Common/Interfaces`, implementations in `SmartInventory.Provisioning.Jobs`:

```csharp
public sealed record EmailMessage(string To, string Subject, string Body);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public interface IEmailGenerator
{
    EmailMessage GenerateTenantInvitation(TenantRequest tenantRequest, string activationUrl, DateTime expiresAt);
}
```

- `FakeEmailSender` logs the message (`To`, `Subject`, `Body`) at Information level and returns `Task.CompletedTask` (no `async` without `await`). Testing only.
- `BasicEmailGenerator` reads `templates/tenant-invitation-template.txt` and `templates/policy-and-conditions.md`, replaces `{{OwnerName}}`, `{{TenantName}}`, `{{ActivationUrl}}`, `{{ExpiresAt}}` (UTC, ISO 8601) and `{{PoliciesAndConditions}}`. Subject: `Your {TenantName} invitation`.
- Add the `{{PoliciesAndConditions}}` placeholder to `tenant-invitation-template.txt`.
- Templates are **not embedded**: they must be editable without recompiling. The Jobs `.csproj` copies `templates\**\*` to the output folder (`CopyToOutputDirectory` `PreserveNewest`), so they also land in the output of the API and the worker, which reference the Jobs project.
	- `BasicEmailGenerator` reads them from `Path.Combine(AppContext.BaseDirectory, "templates", ...)`.
	- It reads them on every email, without caching, so an edit to the deployed files takes effect on the next email without restarting the worker.
	- A missing template file fails the job (Hangfire retries it) and logs the full path that was tried.
- Scriban or HTML templates may come later.

### 7. API (`PublicEndpoints.cs`, under `/api/v1`, `.AllowAnonymous()`)

- No GET endpoint: the email links straight to the UI (see 5), so the API has nothing to redirect.
- `POST /api/v1/public/acceptinvitation` with body `{ "code": "..." }` (API validator: code required).
	- `AcceptTenantInvitationCommand` + handler + validator in `Application/Features/TenantInvitations/Commands/AcceptTenantInvitation`.
	- The handler hashes the code, loads the invitation and its request, calls `tenantRequest.AcceptInvitation(utcNow)` and returns the result. It **must not throw** for `Expired`, otherwise `UnitOfWorkBehavior` skips `SaveChangesAsync` and the `Expired` status is lost.
	- Responses:
		- `Accepted`, `AlreadyAccepted` → `200` with `{ tenantRequestId, status }`;
		- `Expired` → `410 Gone`;
		- `Revoked` → `409 Conflict`;
		- unknown code → `404` (`EntityNotFoundException`).
- Build the API, run `npm run generate:contracts`, commit the OpenAPI JSON and the generated client.

### 8. UI (`src/provisioning-ui/src/features/public/provisioning`)

- Public routes, outside `MsalAuthGate` (the owner is not an Entra user):
	- `/provisioning` → `TenantProvisioningWelcome`: reads `code` from the query string, posts the acceptance once, then shows:
		- accepted or already accepted → "Under construction" (keeps the `tenantRequestId` from the response);
		- expired → "This invitation has expired";
		- no `code`, unknown code or revoked → "This invitation is not valid".
- This folder will hold the whole provisioning wizard; its steps are defined in a later feature, which will use the `tenantRequestId` returned by the POST (a better way to identify the owner will be decided then).
- MSW mock handler for the POST, so `npm run dev` with mocks works.

## Implementation slices
1. **Domain + persistence**: remove `InvitationCode`, add `TenantInvitation`, `InvitationAcceptanceResult`, `TenantRequest.AcceptInvitation`, configuration, migration, domain tests.
2. **Application + jobs**: `Hash`, settings, email interfaces and implementations, templates, `IInviteTenantRequestJob`/`InviteTenantRequestJob`, event handler change, worker DI, unit tests.
3. **API**: `AcceptTenantInvitationCommand`, POST endpoint, contracts regenerated, unit tests.
4. **UI**: route, `TenantProvisioningWelcome`, API hook, MSW handler.

## Acceptance criteria
- [ ] Accepting a tenant request enqueues `IInviteTenantRequestJob` on the `notification-jobs` queue with the request id.
- [ ] The job creates exactly one invitation per request, stores only the hash, and the email (logged by `FakeEmailSender`) contains an activation URL of the form `{RedirectUrl}/provisioning?code={code}`, the expiration date and the policies and conditions.
- [ ] Re-running the job for a request that already has an invitation, or that is no longer `Invited`, does nothing.
- [ ] `POST acceptinvitation` moves the request to `Provisioning`; posting again returns `200` without changes; posting after `ExpiresAt` returns `410` and the request is `Expired`.
- [ ] The UI landing page shows "Under construction" after a successful acceptance.

## Tests
Basic coverage, no more. Unit (`SmartInventory.Provisioning.UnitTests`):
- Domain: `TenantInvitation` (`Create`, `Accept`, `IsExpired`) and `TenantRequest.AcceptInvitation` (each result, and the `Invited → Provisioning` / `Invited → Expired` transitions), next to `TenantRequests/TenantRequestStatusTransitionTests.cs`.
- `TenantRequestInvitedEventHandler`: enqueues the job with the request id.
- `InviteTenantRequestJob`: creates the invitation and sends one email; skips when not found, not `Invited`, or an invitation already exists.
- `BasicEmailGenerator`: all placeholders replaced.
- `AcceptTenantInvitationCommandHandler`: accepted, already accepted, expired, unknown code.
- API validator for the POST request.
- No integration tests (project rule). No Playwright tests for this feature (nothing meaningful to test in the UI yet).

## Definition of done
- `dotnet build SmartInventory.Provisioning.slnx`, `dotnet build SmartInventory.Provisioning.Worker.slnx` and `dotnet test tests/SmartInventory.Provisioning.UnitTests` pass.
- `SmartInventoryManagement.slnx` still builds and `tests/SmartInventory.UnitTests` pass (shared `SmartInventory.Domain` changed).
- OpenAPI JSON and `src/provisioning-ui/src/generated` regenerated with `npm run generate:contracts` and committed.
- `npm run build` passes; the existing Playwright tests still pass (no new ones).
- `npm run lint` is run:
  - **errors** are fixed;
  - **warnings** are not fixed: list them in the hand-off for review.
  - `src/generated/api/**` and `src/components/ui/**` (shadcn) are out of scope; they are already in the ESLint `globalIgnores`.
- Work on branch `features/0002-invite-tenant-owner`; commit messages prefixed with `0002`.

## Open questions
- None.

Resolved: the FakeEmailSender logs the email. The activation link goes straight to the UI (`{RedirectUrl}/provisioning?code={code}`); there is no GET endpoint.

## Related ADRS or Features
- Feature 0001 Accept Tenant Requests
- ADR 0006 Tenant provisioning (invitation tokens, tenant request state machine)

## Known Gaps Notes
Found in the review of this feature. They are accepted for now and not fixed in the code.

- **Enqueuing the invitation job can fail after the request is accepted.** Domain events are published after the save, so if `TenantRequestInvitedEventHandler` cannot enqueue `IInviteTenantRequestJob` (for example, the Hangfire database is down), the `PATCH` returns `500` but the request is already `Invited`. No job exists, so no invitation or email is created. Accepting again returns `409`, and the UI lists only `Requested` requests, so an operator cannot recover it from the UI. Hangfire retries do not help: they cover a job that fails, not one that was never enqueued. A later feature needs a recovery path, such as re-enqueuing from the UI or a recurring job that looks for `Invited` requests without an invitation.
- **Invitations cannot be resent.** ADR 0006 (section 1) makes Provisioning responsible for resending invitations, but this feature does not implement it. The rule of one invitation per request (`CreateInvitation` and the unique index on `TenantRequestId`) blocks a second one, so the resend feature must decide whether to replace the existing invitation or allow several. After an invitation expires, the owner can only submit a new tenant request.
- **`FakeEmailSender` is the only `IEmailSender`, in every environment.** No email is sent: the message is only logged, including the activation URL with the raw code. There is no plan to build a real sender for now. One is needed before a real tenant owner can be invited, and `FakeEmailSender` must not be used with real invitations because anyone who can read the logs can accept them.
