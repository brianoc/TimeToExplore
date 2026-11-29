# Handoff

**Active plan (2026-11-29): fix the four high-priority audit findings on `work/fix-first-debt`.**

Worktree: `/Users/brian.oconnor/.local/share/opencode/worktree/6479b2/fix-first-debt`.

## Steps

1. Block Begin from adopting a preview while a replacement is building or after the preview's arrival style or burn level no longer matches.
2. Separate finite-burn reference gravity from the integrator's mutable prepared field.
3. Add `SolarSystem.unity` to Build Settings and test the normal startup-scene path.
4. Close `check_plan.py` blind spots for deleted files, `.meta`-only edits, and package changes.

## State

- Step 1 done: committed as `3d371e7f4f6a8ea2266ffca4c2c6e79d6224c882` with `Review: 2 findings — 2 fixed`. The active-build test uses a same-style, same-level replacement, so the building-state guard is the only reason Begin replans.
- Step 2 staged: `Autopilot` now rebinds only full-field finite burns to a forked reference field. Two-body burns stay null-backed, and plans without a full-field finite burn need no reference field. The off-plan regression and custom-field contract are covered. All three review findings are fixed. The step 2 gate passed in 70 s. No commit exists yet.
- Next: return the revised staged diff to a fresh-context reviewer. Do not commit before that review. Step 3, the Build Settings startup-scene fix, follows the reviewed step 2 commit.

## Verification

- Step 1 command: `PYTHON="$PWD/.venv/bin/python" TMPDIR="/private/var/folders/v9/v7grv00x3sg_y25z8p0p_gdc0000gn/T/opencode" tools/check.sh --changed --filter 'FlightSessionTests|SolarSystemHudTests'`.
- Step 1 result: all checks passed in 675 s after the review fixes. The fast gates passed, and the filtered Unity EditMode run reported 0 failed and 0 skipped.
- Step 2 command: `PYTHON="$PWD/.venv/bin/python" TMPDIR="/private/var/folders/v9/v7grv00x3sg_y25z8p0p_gdc0000gn/T/opencode" tools/check.sh --tests flight,deep --filter 'FiniteBurnArcTests|FlightExecutionTests'`.
- Step 2 result: all checks passed in 70 s. The fast gates passed, and the filtered Unity EditMode run reported 0 failed and 0 skipped.
- Step 2 publication binding: `PYTHON="$PWD/.venv/bin/python" TMPDIR="/private/var/folders/v9/v7grv00x3sg_y25z8p0p_gdc0000gn/T/opencode" tools/check.sh --tests deep --filter 'FlightSessionTests.APublishedPlanBindsItsFiniteBurnsToTheFlightsField'` passed all checks in 57 s, and the filtered Unity EditMode run reported 0 failed and 0 skipped.
- Step 3: `tools/check.sh --changed --filter SceneSmokeTests`.
- Step 4: `tools/check.sh --fast --filter` is not applicable; use `tools/check.sh --fast`.
- Final integration: `tools/check.sh --tests core,flight,presentation,smoke,playmode`.

## Traps

- The person's Unity editor is open in the main checkout. Run Unity only through this worktree's isolated `.cache/test-project`.
- The slower filtered fixtures can take more than 120 seconds. Keep the 20-minute command-runner timeout.
- `BeforePreviewBuildForTest` is an internal test gate. The shipped scene leaves it null. A superseded `_buildingPreview` can remain briefly, so the Begin guard checks its generation.
- Publication binding and flight-time reference binding are different. Before Begin, published finite burns use the session's `_gravity`. The `Autopilot` constructor rebinds them to its reference field.
- Prepare the actual field at the off-plan state before `ComputeForArc`. The regression must snapshot that position and active set before the reference query.
- `GravityField.Fork` shares the immutable source selection but owns independent active-set and stage caches. It copies the filter result, `FloorMps2`, and `MaxActiveBodies`.
- A custom `IGravityField` needs an explicit separate reference field only when the plan has a full-field finite burn. `ZeroGravityField` is stateless and may be shared.
- Every commit needs a fresh-context staged-diff review and a `Review:` line.
- Do not push. Keep `main` for the person's test and merge.
- Design context: [powered-leg floor](Docs/simulation/powered-leg-floor.md), [architecture](Docs/technical/architecture.md), [testing](Docs/technical/testing.md), [working agreement](Docs/working-agreement.md).
