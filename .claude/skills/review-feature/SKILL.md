---
name: review-feature
description: Review a finished feature against its spec, the ADRs and this repository's conventions, and report every mismatch between the three. Read-only. Use when the user asks to review a numbered feature or check that it matches its docs (e.g. "/review-feature 0003", "does feature 0003 match the ADRs?"). For a generic bug hunt use /code-review instead.
argument-hint: NNNN
context: fork
agent: general-purpose
background: false
disallowed-tools: Edit, Write, NotebookEdit
---

# Review feature $ARGUMENTS

You review work you did not write, to prepare the developer's own review. The developer decides what to do with each finding.

**Report only.** Change nothing: no file edits (through the shell either), no commits, no branch switches, no pushes, no PR comments. Read other revisions with `git show <ref>:<path>` and `git grep <pattern> <ref>` instead of checking them out.

`/code-review` covers generic bugs and `verify.ps1` covers build, tests and lint. Do not repeat them; spend the effort on what only this repository's documents can tell you.

## 1. Find what to review

1. The spec is `docs/features/$ARGUMENTS-*.md`. If there is no number or no such file, say so and stop.
2. The branch is `features/$ARGUMENTS-*` (local, else `origin/`). Do not use `feature/...` branches or search commits by number: older work reused the same numbers for something else.
3. The range depends on whether the branch is merged:
   - **Not merged:** `<base>...<branch>`, where base is `main`. The reviewed revision is the branch tip.
   - **Merged:** find the merge commit on `main` (`git log --merges --oneline main`), then use `<merge>^1...<merge>^2`. The reviewed revision is `<merge>^2`. Before reporting a finding, check whether `main` already fixed it, and say so if it did.
4. If the branch is checked out and has uncommitted changes, review the commits only and mention the uncommitted files in the report. The exception is uncommitted integration tests: read them and count them as coverage in section 3, marked `uncommitted`.

Read the spec, the docs and the code **at the reviewed revision**, then read the whole diff, skipping only generated files (`src/provisioning-ui/src/generated`, the OpenAPI JSON, EF `*.Designer.cs` and snapshots). Read the migrations themselves.

## 2. Alignment: ADRs ↔ feature doc ↔ implementation

This is the main part of the review. Read the spec, every ADR and feature it links to, and any other ADR in `docs/adr/` that decides something the diff touches: a missing link is itself a gap. Respect ADR status and "Superseded decisions" sections.

List the concrete statements each document makes (names, statuses, transitions, routes, response codes, queues, settings, ownership, security rules), then compare them in every direction:

| Compare | Look for |
|---|---|
| ADR ↔ feature doc | The doc contradicts an ADR, changes a decision without an ADR update, or leaves out an ADR requirement or risk mitigation that applies to it |
| Feature doc ↔ code | Something specified is missing, partial or different; something implemented is not in the doc |
| ADR ↔ code | The code breaks a decision, even when the feature doc is silent about it |
| Document ↔ itself | Sections of one document that disagree, a status or checklist that is out of date, open questions that the code already answered |
| `CLAUDE.md` ↔ code | A statement the feature made false |

Classify each mismatch:

- **Contradiction:** two sources say different things.
- **Missing:** documented, not implemented.
- **Undocumented:** implemented, not documented. Report it when it is a decision someone would need to know (behaviour, contract, data, security, dependency), not for ordinary implementation detail.
- **Deferred:** a document explicitly postpones it (out of scope, known gap). This is not a defect; list it separately so the developer stays aware of it.

Do not assume the document is right and the code wrong. Quote or cite both sides, and say which one you think should change and why.

## 3. Spec coverage

- **Acceptance criteria:** for each one, find the code that satisfies it and the test that proves it. The checkboxes in the doc are not evidence.
- **`Unit` scenarios** (older docs list them under "Tests" instead of "Testing scenarios"): each has a test that would fail if the behaviour broke. Read the assertions; a matching test name is not enough.
- **`Integration` scenarios** are the developer's to write, so a missing test is never the implementer's defect, but the merge must not hide it. Classify each scenario as `covered`, `partial` (say which part is missing) or `no test`, reading the assertions as for `Unit`. Committed and uncommitted tests both count. Then:
  - **The developer has not started them** (no integration test for this feature, committed or not): list them as pending in section 6 of the report, without finding numbers.
  - **The developer has started them, or the branch is merged:** report each `partial` or `no test` scenario as its own numbered finding: type `untested`, severity Medium, action `add test`. One finding per scenario.
  - **The developer accepted the gap** in the spec or in `docs/KNOWN_ISSUES.md`: list it as deferred, and cite where.

## 4. Project rules and known traps

Check the diff against `CLAUDE.md`: "Project rules", "Architecture", "Conventions" and "Auth defaults". It explains each rule; these are the ones that break silently:

- Tenancy: `IgnoreQueryFilters`, `ExecuteUpdate`, `ExecuteDelete`, manual `TenantId` filters, a cache key not built by `ICacheKeyFactory`, an S3 key outside `tenants/{tenantId}/`.
- Auth: a new `.AllowAnonymous()` / `[AllowAnonymous]`, a public endpoint outside `PublicEndpoints.cs`, identity taken from the request body.
- Persistence: a handler that throws after changing state it needs saved, a domain event handler that modifies entities, a child entity with a preset key and no `DbSet.Add`.
- Jobs: not safe to retry, or a queue no running server consumes.
- Domain: status transition rules outside the entity.
- Secrets: codes or tokens stored unhashed, logged or put in exception messages.
- Contracts: an endpoint or contract change without the regenerated OpenAPI JSON and client.

## 5. Verify before reporting

Try to disprove each finding: open the code around it, follow the callers, and look for the document section that allows it. Drop what does not survive. If you cannot settle one, keep it and mark it `unconfirmed` with what would settle it. Do not pad the report: "no findings" is a valid result for any section.

Severity:

- **High:** breaks an ADR decision, security, tenant isolation, data, or an acceptance criterion. Say what the real exposure is: who can do or see what, and when.
- **Medium:** a real mismatch or an untested required behaviour that should be settled before the merge.
- **Low:** stale wording or a minor gap.

## 6. Report

Your final message is the report, in the order below. The developer answers it finding by finding ("F1 fix, F2 document, F3 discard"), so every finding must be identifiable on its own:

- **Number** the findings `F1`, `F2`, ... in one sequence for the whole report, most severe first. Sections 3, 4 and 8 refer to the same numbers; never restart or reuse one. One finding per number: do not merge problems that could get different actions.
- **Main file:** give each finding the one file where the problem originates, the file the developer would open first: `path:line` from the repository root. If something is missing, use the file where it belongs; if the fault is in a document, use the document. Other files go in the details.

1. **Verdict:** what matters most, in one or two sentences, and the range and revision reviewed. Then always these three lines:
   - **Ready for the developer's review:** yes / no, and why.
   - **Ready to merge:** yes / no, and why. It is "no" while a High or Medium finding is open, or while an `Integration` scenario is `partial` or `no test` and the developer has not accepted the gap. If the branch is already merged, say what the merge left open instead.
   - **Integration scenarios:** the count and the missing ones, e.g. "1 of 6 covered; S9 partial; S10 to S13 no test". Say which coverage is uncommitted.
2. **Findings:** table with every finding: `#`, severity, type (a mismatch type from section 2, or `untested`, `rule`, `bug`), the problem in one line, main file, suggested action (`fix code`, `add test`, `update doc`, `update ADR` or `decide`).
3. **Alignment details:** for each mismatch, by number: what the ADR says, what the feature doc says, what the code does (write "silent" where a source says nothing), and which side should change and why.
4. **Other details:** for each remaining finding, by number: the concrete situation that goes wrong, and the suggested fix.
5. **Acceptance criteria:** table: criterion, met / partial / not met, code, test.
6. **Deferred and pending:** documented deferrals that apply to this feature, and a table with every `Integration` scenario: number, `covered` / `partial` / `no test`, the test, and its finding number if it has one.
7. **Read first:** the three to five files where the developer's attention is worth most, with the reason.
8. **Outside this feature:** mismatches you came across that this feature did not cause, numbered in the same sequence and listed in the findings table as `outside`. Do not go looking for them.
9. **Not checked:** anything you skipped or could not verify. Say that you did not run the build or the tests.

Refer to code as `path:line` with the path from the repository root, and to documents by file and section.
