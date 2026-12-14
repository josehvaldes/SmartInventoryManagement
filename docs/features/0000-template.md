# Feature Record Template 

## Status: 
{Proposed | Accepted | Deprecated | Superseded}

## Date: 

## Context
What problem are we solving?

## Decision
What did we decide ?

## Implementation slices

## Acceptance criteria
Each slice ends with everything building and its tests passing.

## Testing scenarios
One row per behaviour, written as Given/When/Then. **Level** says where the scenario is tested:
- `Unit`: written with the slice (mandatory).
- `Integration`: written by the developer after the slices are done; the AI does not add integration tests unless told to.
- `E2E`: Playwright, only when the feature asks for it.

| # | Slice | Given | When | Then | Level |
|---|---|---|---|---|---|
| S1 | 1 | {precondition} | {action} | {expected result} | Unit |
| S2 | 2 | | | | Integration |

## Tests

## Definition of done

## Open questions

## Related ADRS or Features
