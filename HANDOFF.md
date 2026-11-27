# Handoff

**Active plan: route options (2026-11-27).** The plan is on `main`:
[Route options](Docs/production/route-options-plan.md). Work happens on
`work/route-options`.

## Done

- **Phase 0 — typed refusal and diagnostics.** `CoastRefusal` and
  `CoastRefusalInfo` are in
  `TimeToExplore/Assets/Scripts/Simulation/CoastRefusal.cs`.
  `TrajectoryPlan.Refusal` / `RefusalInfo` and the planner's private
  `BuildResult` carry the class; `InfeasibleReason` is byte-for-byte unchanged.
  One `CoastRefusalClassifier` maps every sentence family. The `--probe` line
  prints the class, transfer angle, available time and climb time, and the
  matrix JSON gained `refusal` / `retryRefusal`. No plan, seed, tolerance or
  gate moved.
- Tests: `CoastRefusalTests` covers all seven classes with the exact sentences
  and the diagnostics; `tools/test_dotnet_bench.py` runs the probe and fails if
  the class or a number is missing.

## Next

**Phase 1 — the second burn can accelerate.** Gate on
`CoastRefusal.BrakeDirection` only; the deceleration check stays the default.
Then Phase 2 (geometry seed and next-window metadata), and **stop for the
Phase 2 checkpoint** before Phase 3.

## Verify

- Phase gate:
  `PYTHON=/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python tools/check.sh --changed`
- Last result: `tools/check.sh --changed` passed in 100 s; the EditMode
  `flight` suite reported 0 failed and 0 skipped, and the OKF bundle reported
  58 concepts, 0 warnings and 0 errors.
- Probes:
  `tools/dotnet-bench.sh --probe-from Jupiter --probe-to Earth --probe-days 400 --probe-level 1`
  and `--probe-from Mars --probe-to Earth --probe-days 54 --probe-level 0.3`.
- Matrix: `tools/dotnet-bench.sh --matrix --runs 1`. Last result: the same 25
  refusals (18 `ShortWayGeometry`, 7 `Climb`) and the same 31 plots.

## Traps

- A fresh worktree has no `.venv`. Point `PYTHON` at
  `/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python`, or use
  `uv run --with pyyaml python tools/validate_okf.py`.
- `PlanAtDuration`'s short-coast retry still tests the sentence
  (`short-way` / `Lambert`), not the enum. Do not widen it to the whole
  `ShortWayGeometry` class: seam and clearance refusals that never took the
  rescue would start one and could move a plan.
- The probe accepts planet names in either case, and `tools/dotnet-bench.sh`
  now passes the probe flags through. Use the documented capitalised form.
- Do not touch the camera or docs changes that came with the Unity 7 merge.
- Do not push or merge `main` until the person testing confirms the result.

Start from [the plan](Docs/production/route-options-plan.md),
[the design bundle](Docs/index.md), and
[the working agreement](Docs/working-agreement.md).
