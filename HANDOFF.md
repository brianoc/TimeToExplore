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
- **Phase 1 — the second burn can accelerate.**
  `SecondBurnSense` (`Brake`, `Accelerate`) is on `TrajectoryPlan`.
  `BuildBurnCoastBurn(..., accelerateSecondBurn)` seeds the second burn along
  the arrival velocity and suspends the deceleration test for that build only;
  `PlanAtDuration` takes it after a `BrakeDirection` refusal and nothing else
  does. `PlanFastest`, `Plan`, the floor search, `PlanCoastAtDuration` and the
  default `Build` are untouched. The flight report's drive row and phase label
  say **Second burn** / `second burn` when it accelerates. Reason and
  measurements: [Burn–coast–burn](Docs/simulation/burn-coast-burn.md#the-second-burn-may-accelerate).
- Tests: `BurnCoastBurnTripPlannerTests` adds the two accelerated anchors, the
  unchanged deceleration anchors and the gate; `FlightReportTests` pins the
  wording; `tools/test_dotnet_bench.py` runs both probes.

## Next

**Phase 2 — geometry seed and next-window metadata.** Gate on
`CoastRefusal.ShortWayGeometry`: scan the target's heliocentric longitude for
the next prograde-short window, seed the existing bracket there, and add
`NextWindowJulianDate` / `NextWindowKind` to the refused plan. `Mars → Earth`
should seed at ~60 d and `Neptune → Venus` at ~186 d; a window beyond the cap
still refuses with the date. See the plan's Phase 2.

Then Phase 3 (prograde long-way with the 0.05 AU clearance gate), Phase 4
(Jupiter departure) and Phase 5 (route choice).

## Verify

- Phase gate:
  `PYTHON=/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python tools/check.sh --changed --deep`
- Last result: `tools/check.sh --changed --deep` **passed in 939 s** (2026-11-27).
  The fast gates and the Unity EditMode `flight;deep;presentation;smoke` suites
  reported **0 failed and 0 skipped**; the OKF bundle reported 58 concepts, 0
  warnings and 0 errors.
- Probes:
  `tools/dotnet-bench.sh --probe-from Mercury --probe-to Venus --probe-days 35 --probe-level 0.3`
  and `--probe-from Mercury --probe-to Earth --probe-days 60 --probe-level 0.3`.
  The `coast` line still refuses `BrakeDirection`; the `full` line plots
  35.00000 d / 105,152.2 m/s and 60.00000 d / 113,396.3 m/s, both nine arcs at
  2.9420 m/s², sense `Accelerate`.
- Matrix: `tools/dotnet-bench.sh --matrix --runs 1`. Last result: the same 25
  refusals and the same 31 plots, because the matrix plots through
  `PlanFastest`.

## Traps

- A fresh worktree has no `.venv`. Point `PYTHON` at
  `/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python`, or use
  `uv run --with pyyaml python tools/validate_okf.py`.
- `PlanAtDuration`'s short-coast retry still tests the sentence
  (`short-way` / `Lambert`), not the enum. Do not widen it to the whole
  `ShortWayGeometry` class: seam and clearance refusals that never took the
  rescue would start one and could move a plan.
- The accelerating second burn is deliberately absent from `PlanFastest`, so a
  route that only plots through it still refuses in the matrix and in the
  session's first plot. Do not read the matrix refusal count as "the variant
  does not work"; use the probe's `full` line.
- The variant takes no pin seed. A seed from a neighbouring build belongs to
  the deceleration basin; passing one into the prograde build would pull it
  back.
- The probe accepts planet names in either case, and `tools/dotnet-bench.sh`
  passes the probe flags through. Use the documented capitalised form.
- Do not touch the camera or docs changes that came with the Unity 7 merge.
- Do not push or merge `main` until the person testing confirms the result.

Start from [the plan](Docs/production/route-options-plan.md),
[the design bundle](Docs/index.md), and
[the working agreement](Docs/working-agreement.md).
