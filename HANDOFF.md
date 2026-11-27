# Handoff

**Active plan: route options (2026-11-27).** The phased plan is
[Route options](Docs/production/route-options-plan.md). Work is on
`work/route-options`; `main` is untouched.

## Done

- The plan, its decisions, the index link and the log entry are committed
  (`f80e8e6`, cherry-picked from `work/route-options-plan`).
- The worktree was created from `main` at `be9646b` (Unity 7 project settings).

## Next

**Phase 0 — typed `CoastRefusal` and diagnostics.** No behaviour change. Add the
enum, map the six reason families, expose it on `BuildResult` and
`TrajectoryPlan`, and print it in the `--probe` diagnostic. Then Phase 1 (the
second-burn variant) and Phase 2 (geometry seed and next-window metadata), and
**stop for the Phase 2 checkpoint** before Phase 3.

Read the plan's refusal-gating rule first: every new branch runs only after a
build returns a refused plan; the successful short-way deceleration path does
not change.

## Verify

- Docs: `PYTHON=/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python tools/check.sh --fast`
- Planner: `PYTHON=… tools/check.sh --changed --deep` (about 13 minutes).
- Matrix: `tools/dotnet-bench.sh --matrix --runs 3` before and after.
- Benchmark: `tools/bench.sh` before and after.

Last result: `tools/check.sh --fast` passed in 6 s on this tree.

## Traps

- This worktree has no `.venv`. Point `PYTHON` at
  `/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python`, or use
  `uv run --with pyyaml python tools/validate_okf.py`.
- `main` is on Unity 7 now (`7000.0.0a22`). The plan's refusal measurements were
  taken before the Unity 7 project-settings merge, but the planner sources are
  unchanged; re-measure the matrix before claiming a number moved.
- The plan branch `work/route-options-plan` holds the original plan commit; this
  branch carries the cherry-pick.
- Do not touch the camera or docs changes that came with the Unity 7 merge.
- Do not push or merge `main` until the person testing confirms the result.

Start from [the plan](Docs/production/route-options-plan.md),
[the design bundle](Docs/index.md), and
[the working agreement](Docs/working-agreement.md).
