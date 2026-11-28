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
  does. The flight report's drive row and phase label say **Second burn** /
  `second burn` when it accelerates.
- **Phase 2 — geometry seed and next-window report.** `ShortWayWindowScan` runs
  only on a `CoastRefusal.ShortWayGeometry` result, seeds the same bracket at
  the window × 1.05 when it is inside the growth cap, and reports
  `NextWindowJulianDate` when it is not. **Mars → Earth** plots 54.32469 d /
  97,157.7 m/s; **Neptune → Venus** 185.81001 d / 981,499.9 m/s; **Earth →
  Saturn** refuses with its 2030-05-14 window.
- **Phase 3 — prograde long-way branch: measured and rejected.** The 0.05 AU
  floor rejects 13 of 18 routes; no production code shipped. Phase 2's
  next-window report is the phase's contribution.
- **Phase 4 — the Jupiter departure: diagnosed, and the grid is not the lever.**
  The break solve kept returning the whole-trip cap; the honest refusal is now
  `Thrust` with a break bounded to half the parking period
  (`BreakPeriodFraction = 0.5`), and the split's rank-only cost rejects a
  candidate whose break did not cross. The conic parking orbit at 80,400 km sits
  in 19.6 m/s² against a 9.7 m/s² drive, so the grid cannot help.
- **Phase 4b — the powered climb: shipped, and the exit is met.**
  `Jupiter → Earth` at 1 g plots and certifies: **200.00000 d, 1,936,522.2 m/s,
  9.7000 m/s² peak, 8 arcs, 319 km clearance**, with a **98,986.4 s (1.1457 d)**
  finite burn from the parking orbit to the 49,169,399 km ceiling. The model is
  `TryBuildPoweredClimb` / `TrySolvePoweredClimb` and
  `FiniteBurnArc.Simulate`; the arc is `FlightPhase.Climb`; the report's drive
  row is **Powered climb**. It runs only after a `Thrust` refusal, only when
  `GM / r² > a`, and only at 1 g or above. The ballistic path is unchanged and
  switchable with `UsePoweredClimb` for tests. Matrix **36 plots / 20 refusals
  → 39 / 17**; only Jupiter → Mercury (7.70427 d), Venus (45.52876 d) and Earth
  (85.47083 d) flip, at their existing 1 g retry, and no other cell moves.
  Detail: [The powered climb](Docs/simulation/powered-climb.md),
  [ADR-028](Docs/decisions/adr-028-powered-climb.md),
  [Planning
  performance](Docs/technical/planning-performance.md#the-powered-climb-2026-11-28).

## Next

**Phase 5 — route choice.** The planner capability and the Jupiter exit are in
place. Build 5a's `RouteCandidate` model and session cache, then 5b's compact
route list. Keep the default selection as today's `PlanFastest` result; the
second-burn variant is not a row; 5c (future departure) stays deferred. The
plan and its gates are in
[Route options](Docs/production/route-options-plan.md#phase-5--route-choice).

## Verify

- Branch gate this step:
  `PYTHON=/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python tools/check.sh --changed --deep`
- Last result: **passed in 960 s** (2026-11-28). The diff selected the EditMode
  `flight;deep;presentation;smoke` suite: **580 tests, 0 failed, 0 skipped**.
  The fast gates passed too (OKF bundle: 60 concepts, 0 warnings, 0 errors).
- Probes:
  `tools/dotnet-bench.sh --probe-from Jupiter --probe-to Earth --probe-days 200 --probe-level 1`
  plots the certified plan; `--probe-level 0.3` still refuses `Thrust`; the
  400 d probe refuses `ShortWayGeometry`.
- Matrix: `tools/dotnet-bench.sh --matrix --runs 1` → **39 plots / 17 refusals**.
  The three flips are Jupiter's 1 g retries; every earlier plot is unchanged.

## Traps

- **The powered climb is level-gated at 1 g on purpose.** At 0.3 g the spiral
  would fly, but the matrix reaches Venus, Saturn, Uranus and Neptune with its
  1 g retry; taking the climb at 0.3 g moves those plots. Lowering
  `PoweredClimbMinimumLevelG` is a deliberate re-baseline, not a tweak.
- **The climb solve and the reported arc must keep the same sample count and
  field.** They share `PoweredClimbCertifiedSamples` (or the search count) so the
  climb's end state is the departure burn's start arithmetically. Changing one
  without the other opens the climb-to-burn seam.
- **The powered departure-burn seed is intentionally different.** A powered
  climb exits far faster than a conic, so the burn is seeded from the change
  from the climb's end velocity (`pass == 0` only). The ballistic path keeps its
  old scalar seed; do not unify them, or existing plans move.
- **Do not cap the break solve at a fraction of the parking period.** Honest
  forced breaks sweep 2.478 turns at the Mars 54.32469 d floor and up to 10.44
  turns in the matrix. `BreakPeriodFraction` bounds only the reported duration
  of a failed solve.
- **Keep the rank-only break-flyability rejection.** Without it the split picks
  a v∞ whose break never crosses (measured: Venus → Mars 0.3 g flew a 4.97 m/s²
  peak while the level was 2.94).
- **Do not re-open the long-way branch without new geometry.** A >π sweep puts
  the perihelion inside the departure orbit; the 0.05 AU floor is the answer,
  not a loosening.
- **The matrix's Mars → Earth `floorDays` is `PlanFastest`'s full-blast
  crossing**, not the 54.32 d coast floor. Use the probe or the floor test.
- `FlightExecutionTests.MarsToEarthAtTheEpochFindsTheNextShortWayWindow`
  replaces the old retrograde-refusal test. Do not restore it.
- Do not touch Phase 1's accelerating variant, Phase 0's classifier, or the
  Phase 2 window scan. Each is refusal-gated on its own class.
- The six-route benchmark has **no Jupiter departure** case (Earth leaves from
  Gateway, Jupiter is only a target), so `tools/bench.sh` has no route to
  re-record for this step.
- A fresh worktree has no `.venv`. Point `PYTHON` at
  `/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python`.
- Do not push or merge `main` until the person testing confirms the result.

Start from [the plan](Docs/production/route-options-plan.md),
[the design bundle](Docs/index.md), and
[the working agreement](Docs/working-agreement.md).
