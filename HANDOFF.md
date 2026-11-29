# Handoff

**Active plan (2026-11-29): fix the four high-priority audit findings on `work/fix-first-debt`.**

Worktree: `/Users/brian.oconnor/.local/share/opencode/worktree/6479b2/fix-first-debt`.

## Steps

1. Block Begin from adopting a preview while a replacement is building or after the preview's arrival style or burn level no longer matches.
2. Separate finite-burn reference gravity from the integrator's mutable prepared field.
3. Add `SolarSystem.unity` to Build Settings and test the normal startup-scene path.
4. Close `check_plan.py` blind spots for deleted files, `.meta`-only edits, and package changes.

## State

- Done: review worktree created; baseline audit passed `tools/check.sh --fast` and `tools/check.sh --tests core,flight,presentation,smoke,playmode`.
- Step 1 done: both review findings are fixed and the narrow gate passed. The active-build test now uses a same-style, same-level replacement, so the building-state guard is the only reason Begin replans.
- Next: return the new staged diff to the reviewer. Commit step 1 only after that review passes.
- No step commits yet. The step 1 tree is staged and uncommitted.

## Verification

- Step 1 command: `PYTHON="$PWD/.venv/bin/python" TMPDIR="/private/var/folders/v9/v7grv00x3sg_y25z8p0p_gdc0000gn/T/opencode" tools/check.sh --changed --filter 'FlightSessionTests|SolarSystemHudTests'`.
- Step 1 result: all checks passed in 675 s after the review fixes. The fast gates passed, and the filtered Unity EditMode run reported 0 failed and 0 skipped.
- Step 2: `tools/check.sh --changed --deep --filter FiniteBurnTests` plus the flight-execution fixture.
- Step 3: `tools/check.sh --changed --filter SceneSmokeTests`.
- Step 4: `tools/check.sh --fast --filter` is not applicable; use `tools/check.sh --fast`.
- Final integration: `tools/check.sh --tests core,flight,presentation,smoke,playmode`.

## Traps

- The person's Unity editor is open in the main checkout. Run Unity only through this worktree's isolated `.cache/test-project`.
- The filtered fixtures need more than 120 seconds. Keep the 20-minute command-runner timeout.
- `BeforePreviewBuildForTest` is an internal test gate. The shipped scene leaves it null. A superseded `_buildingPreview` can remain briefly, so the Begin guard checks its generation.
- Every commit needs a fresh-context staged-diff review and a `Review:` line.
- Do not push. Keep `main` for the person's test and merge.
- Design context: [flight session](Docs/technical/flight-session.md), [architecture](Docs/technical/architecture.md), [testing](Docs/technical/testing.md), [working agreement](Docs/working-agreement.md).
