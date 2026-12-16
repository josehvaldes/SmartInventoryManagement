---
name: feature
description: Implement a feature from its spec in docs/features (NNNN-<name>.md), slice by slice, one commit per slice, until it is ready for the developer's review. Use when the user asks to start, implement or continue a numbered feature (e.g. "/feature 0003", "start feature 0003").
argument-hint: NNNN
---

# Implement feature $ARGUMENTS

The developer approves the spec before you start, then reviews the finished slices, writes the integration tests and asks for the PR. Between those two points you work without approval stops, except for the stop conditions below.

## 1. Read before coding

1. Read `docs/features/$ARGUMENTS-*.md`, its line in `docs/features/roadmap.md`, and every ADR or feature it links to. Read the ADRs in `docs/adr/` for any tenancy, auth or provisioning code the feature touches.
2. Check that the doc is ready:
   - **Open questions** is empty or says "None". Anything left there is a stop-and-ask.
   - **Implementation slices** lists the slices, usually bottom to top (database/domain → application → API → UI).
   - **Testing scenarios** has Given/When/Then rows with a level for each.
3. If the doc is not ready, or it contradicts the code, report the gaps and stop. **Do not edit the feature doc unless the developer tells you to.**

## 2. Branch

Create `features/$ARGUMENTS-<name>` (the doc's file name) from an up-to-date `main`. If the branch exists, continue on it from the first slice without a commit.

## 3. Each slice, in order

1. Write the unit tests for the slice's `Unit` scenarios, then the code. Test names follow `Should_<Outcome>_When_<Condition>`. Unit tests are mandatory for every slice.
2. Do **not** write integration tests or Playwright tests unless the developer told you to (an `Integration` scenario is the developer's to write).
3. While working, use the quick loop: `./scripts/verify.ps1 -SkipIntegration -SkipE2E`.
4. Before the slice's commit, run `./scripts/verify.ps1 -Changed`. It runs the existing tests, integration included, of what the branch affects. It must end with `All steps that ran passed.` (or `Nothing to verify` for documentation only). If Docker is not running, say so in the report instead of skipping silently.
5. After a Provisioning endpoint or contract change, commit the OpenAPI JSON and the regenerated client in the same commit.
6. Commit the slice: one commit, message `$ARGUMENTS <what the slice does>`, ending with the attribution line. Then go straight to the next slice.

## 4. Stop and ask (otherwise keep going)

- A question the doc does not answer, or a choice between designs it does not settle.
- A change that alters an ADR decision (it needs an ADR update or a new ADR).
- A failing check you cannot fix within the slice's scope.
- Code you did not write in the working tree (someone else's changes, leftover debugging code).
- Anything destructive beyond the doc (dropping data the doc does not mention, deleting files).

A fix the feature needs but that is not part of it (a vulnerable package, test infrastructure) goes in its own commit with the same prefix; list it in the report.

## 5. Finish

After the last slice, run the full `./scripts/verify.ps1`, without switches. If it finds a problem, fix it in its own commit.

Do not push or open a PR: the developer reviews first and asks for the PR. Report:

- one line per commit (hash, slice, what it does);
- the last `verify.ps1` summary table;
- lint warnings to review (warnings are listed, not fixed);
- the `Integration` and `E2E` scenarios left for the developer;
- anything you decided that the doc did not spell out, and anything not done.
