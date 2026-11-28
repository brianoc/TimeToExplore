# Handoff

**Active plan: spiral departure and the powered route (2026-11-28).** The plan
is [Spiral departure and the powered route](Docs/production/spiral-route-plan.md),
merged to `main` locally. Start the caretaker from `main` at Phase 0.

## Done

- The plan, its front-loaded decisions, the index link and the log entry are on
  `main`.
- No code from the plan has started.

## Next

**Phase 0 — the comparison instrument.** No production change. Add the
`--powered` compare mode, write `build/powered-comparison.{json,md}`, and pin
the anchors. Then Phase 1 (the spiral departure), Phase 2 (the powered row),
Phase 3 (the sprint, optional), Phase 4 (the table and the docs).

## Verify

- Fast: `PYTHON=/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python tools/check.sh --fast`
- Planner: `PYTHON=… tools/check.sh --changed --deep` (about 13 minutes).
- Matrix: `tools/dotnet-bench.sh --matrix --runs 1`; the before record is
  **39 plots / 17 refusals**.
- Comparison: `tools/dotnet-bench.sh --powered` (Phase 0 onward).

## Traps

- The spiral stops on an energy, not a radius; the conic starts from that state.
- The 34 d SOI coast means the heliocentric leg starts at the exit, not the
  burn. Phase 1 keeps the existing departure date and measures the error.
- The three Jupiter cells the powered climb opened are re-baselined on
  purpose, and their published level may move to 0.3 g; every matrix cell
  outside the Jupiter row must not move, and the Jupiter 0.3 g cells may flip.
- A fourth route row changes the panel height and the layout tests.
