# Handoff

**Active plan: route options (2026-11-27).** The plan is on `main`:
[Route options](Docs/production/route-options-plan.md). Work happens on
`work/route-options`.

## Done

- **Phase 0 — typed refusal and diagnostics.** `CoastRefusal` and
  `CoastRefusalInfo` are in
  `TimeToExplore/Assets/Scripts/Simulation/CoastRefusal.cs`.
  `TrajectoryPlan.Refusal` / `RefusalInfo` and the planner's private
  `BuildResult` carry the class; `InfeasibleReason` is unchanged. One
  `CoastRefusalClassifier` maps every sentence family. The `--probe` line prints
  the class, transfer angle, available time and climb time, and the matrix JSON
  gained `refusal` / `retryRefusal`.
- **Phase 1 — the second burn can accelerate.**
  `SecondBurnSense` (`Brake`, `Accelerate`) is on `TrajectoryPlan`.
  `BuildBurnCoastBurn(..., accelerateSecondBurn)` seeds the second burn along
  the arrival velocity and suspends the deceleration test for that build only;
  `PlanAtDuration` takes it after a `BrakeDirection` refusal and nothing else
  does. `PlanFastest`, `Plan`, the floor search, `PlanCoastAtDuration` and the
  default `Build` are untouched. The flight report's drive row and phase label
  say **Second burn** / `second burn` when it accelerates. Reason:
  [Burn–coast–burn](Docs/simulation/burn-coast-burn.md#the-second-burn-may-accelerate).
- **Phase 2 — geometry seed and next-window report.** `ShortWayWindowScan`
  samples the target at **64** dates across one target orbital period, one
  `ComputeState` each, for the first prograde-short arrival: target 0–180° ahead
  about the ecliptic pole, near-collinear rejected. It runs only on a
  `CoastRefusal.ShortWayGeometry` result. A window inside the growth cap seeds
  the **same** `SearchFloor` bracket at the window × **1.05**, then the normal
  growth, walk-down, bisection and certificate. A window beyond the cap, or a
  seeded search that still refuses, returns the original refusal with
  `NextWindowJulianDate` / `NextWindowKind.ShortWayGeometry`; a feasible plan
  carries `None`. The flight report shows **next short-way window: &lt;date&gt;**
  beside the refusal. **Mars → Earth** now plots a **54.32469 d** coast floor,
  **97,157.7 m/s**, 9 arcs, 319 km clearance (seed 58.76 d); **Neptune → Venus**
  at 1 g plots **185.81001 d**, **981,499.9 m/s**, 8 arcs, 303 km (seed
  198.06 d). **Earth → Saturn** still refuses with its next window at
  **2030-05-14 02:43** (1,276.67 d, cap 1,071.86 d). Detail:
  [Planning performance](Docs/technical/planning-performance.md#the-geometry-scan-2026-11-27)
  and [Burn–coast–burn](Docs/simulation/burn-coast-burn.md#the-geometry-seed).

## Next

**Phase 3 — prograde long-way branch.** Add the 0–360° one-revolution long-way
branch to `LambertSolver`, try it only when the short way rejects the geometry,
and gate every candidate on the **0.05 AU** minimum solar clearance. Rank the
long-way candidate against the short way and the next window; the short-way
default stays the default. Prototype the 18 outer routes at 400 d first: if the
clearance floor rejects most, the phase reduces to the next-window report. See
the plan's Phase 3.

Then Phase 4 (Jupiter departure) and Phase 5 (route choice).

## Verify

- Phase gate:
  `PYTHON=/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python tools/check.sh --changed --deep`
- Last result: **passed in 974 s** (2026-11-27). The EditMode
  `flight;deep;presentation;smoke` suite reported **574 tests, 0 failed, 0
  skipped**; the OKF bundle reported 58 concepts, 0 warnings and 0 errors.
- Probes:
  `tools/dotnet-bench.sh --probe-from Mars --probe-to Earth --probe-days 54.32469 --probe-level 0.3`
  and `--probe-from Neptune --probe-to Venus --probe-days 185.81001 --probe-level 1.0`.
  Both are feasible; the coast and full lines match.
- Matrix: `tools/dotnet-bench.sh --matrix --runs 1`. Last result: **36 plots /
  20 refusals**, against 31 / 25 before. Flips: Mercury → Venus 0.3 g (72.46 d),
  Mercury → Earth 0.3 g (83.00 d), Mars → Earth 0.3 g (6.59 d published,
  54.32 d coast floor), Venus → Uranus 1 g (692.36 d), Neptune → Venus 1 g
  (185.81 d). Every earlier plot keeps its level and floor. 13 of the 20
  refusals carry a next-window date; the other 7 are Jupiter departures.

## Traps

- **The scan starts from the duration the search last asked for**, not the
  initial kinematic seed. Neptune → Venus's initial 20.4 d probe is already
  prograde-short, but a 20 d trip cannot climb; the usable window is 188.6 d
  after the 181.6 d probe. Changing the start back to `estimateSeconds` makes
  that anchor seed at 21.5 d and fail.
- **The cap is the growth loop's reach from that same duration**:
  `max(estimate × 1.2, 1 s) × 1.2¹²` (`GrowthCapSeconds`). Earth → Saturn's
  1,276.67 d window is beyond 1,071.86 d, so it reports the date. Do not drop
  the cap or shrink it to one growth step.
- **The 1.05 margin is measured, not decorative.** Mars → Earth's crossing is
  55.96 d, 54 d refuses and the 58.76 d seed is what lets the walk-down find the
  54.32 d floor. Neptune → Venus is 188.63 d seed / 185.81 d floor.
- **`PlanAtDuration`, `PlanCoastAtDuration` and the window probes do not
  scan.** Only `PlanCoastFloor` → `PlanBurnCoastBurnMinimum` does. Putting the
  scan in `PlanAtDuration` would run it on every slider step and on the matrix
  probe, and would move the fixed-duration answers.
- **The matrix's Mars → Earth `floorDays` is `PlanFastest`'s 6.59 d full-blast
  crossing**, not the 54.32 d coast floor the geometry seed found. Use the probe
  or the floor test for the coast anchor.
- `FlightExecutionTests.MarsToEarthAtTheEpochFindsTheNextShortWayWindow`
  replaces the old `...IsRejectedForARetrogradeTransfer`; the refusal expectation
  is obsolete by design. Do not restore it.
- **The matrix run is slower (120 s)** because refused geometry cells pay their
  seeded searches. That is not the common plot path: a successful plot never
  scans.
- Do not touch Phase 1's accelerating variant, Phase 0's classifier, or the
  short-coast sentence check in `PlanAtDuration`. The new path is
  refusal-gated on `CoastRefusal.ShortWayGeometry` alone.
- A fresh worktree has no `.venv`. Point `PYTHON` at
  `/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python`.
- Do not push or merge `main` until the person testing confirms the result.

Start from [the plan](Docs/production/route-options-plan.md),
[the design bundle](Docs/index.md), and
[the working agreement](Docs/working-agreement.md).
