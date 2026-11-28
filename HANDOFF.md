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
  The honest refusal is `Thrust` with a break bounded to half the parking period
  (`BreakPeriodFraction = 0.5`); the split's rank-only cost rejects a candidate
  whose break did not cross. The conic parking orbit at 80,400 km sits in
  19.6 m/s² against a 9.7 m/s² drive, so the grid cannot help.
- **Phase 4b — the powered climb: shipped, and the exit is met.**
  `Jupiter → Earth` at 1 g plots and certifies: **200.00000 d, 1,936,522.2 m/s,
  9.7000 m/s² peak, 8 arcs, 319 km clearance**, with a **98,986.4 s (1.1457 d)**
  finite burn from the parking orbit to the 49,169,399 km ceiling. Matrix
  **36 plots / 20 refusals → 39 / 17**; only Jupiter → Mercury (7.70427 d),
  Venus (45.52876 d) and Earth (85.47083 d) flip, at their existing 1 g retry.
  Detail: [The powered climb](Docs/simulation/powered-climb.md),
  [ADR-028](Docs/decisions/adr-028-powered-climb.md).
- **Phase 5a — the candidate model and cache: shipped.** `RouteKind`
  (`Fastest`, `Cheapest`, `NextWindow`), `CoastBranch` (`ShortWay`, `LongWay`),
  `RouteCandidate` and the UI-facing `RouteOption` are in
  `TimeToExplore/Assets/Scripts/Simulation/RouteCandidate.cs`.
  `TripPlanner.PlanCandidate` builds one row and `TripPlanner.RouteOptions`
  generates the set: fastest always (the window's `PlanFastest` result at 5a;
  5b moves the row to the published start trip), cheapest always but unbuilt,
  next window always but display only. `FlightSession` exposes `SelectedRoute`,
  `RouteOptions`, `IsRoutePending` and `SelectRoute(RouteKind)`. The plot still
  publishes the start trip and selects `Fastest`; selecting `Cheapest` queues one
  certified `PlanAtDuration` at the window's slow end on the worker and publishes
  it; `NextWindow` returns false and builds nothing. The window, retime and
  pin-seed caches are keyed by the candidate geometry (branch and second-burn
  sense) beside the existing inputs, the prefetch is armed from the selected row,
  and every selection bumps the generation so latest-wins covers the row. The six
  route rows are not a UI: [The route list](Docs/technical/flight-session.md#the-route-list)
  is the session's contract for 5b.

- **Phase 5b — the route-list UI: shipped.** The details panel carries a
  three-row list — **Fastest**, **Cheapest**, **Next window** — between the body
  rows and the trip-time control, and grows by its height. A row shows flight
  time, delta-v, and departure/arrival dates; the selected row is gold; the
  next-window row is disabled and shows the refusal class and date on a refused
  route. Rows are real buttons that call `SolarSystemBootstrap.SelectRoute`,
  which redraws the selected row's plan, and never move the camera. **The
  fastest row now carries the plan the plot publishes**
  (the start trip), not the window's `PlanFastest`, so the row, trajectory,
  slider label, report, and `Begin` agree; `PlanFastest` stays the slider's left
  end. The cheapest row shows **Building…** while its worker build runs and its
  values once it lands. `SolarSystemHudTests` and `BootstrapSmokeTests` cover the
  list, selection, pending state, next-window row, slider/`Begin`, and layout;
  `RouteListCaptureTests` writes `Screenshots/route-list.png`. No plan moved:
  matrix **39 plots / 17 refusals**. See [The route list](Docs/technical/flight-session.md#the-route-list).

## Next

**The route-options plan is complete and ready for the person's test.** Phase 5c
(future departure) remains deferred by decision. The next caretaker step is the
final **bare `tools/check.sh`** on the merged result; no further phase work is
planned.

## Verify

- Branch gate this step:
  `PYTHON=/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python tools/check.sh --tests flight,presentation,smoke`
- Last result: **passed**. EditMode **flight 242**, **presentation 185**, **smoke
  27**, each 0 failed and 0 skipped; fast gates passed (OKF bundle: 60 concepts,
  0 warnings, 0 errors).
- PlayMode: `tools/check.sh --tests playmode` → **11 tests, 0 failed, 0
  skipped**. The capture ran by hand without `-nographics` and wrote
  `Screenshots/route-list.png`.
- Matrix: `tools/dotnet-bench.sh --matrix --runs 1` → **39 plots / 17 refusals**,
  identical to the Phase 4b/5a record in every cell.
- Bench: `tools/bench.sh` before and after on this tree. The three Earth plots
  moved **3193 → 3324 ms (+4.1%)**, **3263 → 2959 ms (−9.3%)** and **5101 →
  5082 ms (−0.4%)**; retimes were +9.0%, −0.8% and +0.3%, and Begin +2.5%,
  −1.0% and −1.5%. Every move is inside the instrument's noise (another Unity
  capture ran on the same machine during the after run), and the drag counts are
  identical (**0 built, 8 from cache, 2 prefetched**), so the route list adds no
  plot build.
- Probes: `tools/dotnet-bench.sh --probe-from Jupiter --probe-to Earth
  --probe-days 200 --probe-level 1` still plots the certified plan.

## Traps

- **The committed benchmark baseline is stale for three routes.** It predates
  Phase 2 (Mars → Earth is recorded as a refusal at 722 ms and now plots in
  5.8 s), ADR-026 (Venus → Earth 38.6 s and Uranus → Earth 36.6 s are pre-fix)
  and the start-trip drag policy (its drag starts at the window minimum).
  `tools/bench.sh` therefore reports −79.5% plots and a +710% Mars → Earth
  plot that are not any recent step's doing. Use a same-tree run for a
  controlled comparison; re-record the baseline on a quiet machine when the
  person approves.
- **The fastest row is the plan the screen holds, not the window minimum.**
  The plot publishes the start trip (eight slider steps above `PlanFastest`) and
  the row carries that same plan. `PlanFastest` is only the slider's left end
  and the source of the next-window date. Do not "align" the row back to the
  minimum: that would make the panel show a plan the trajectory does not fly and
  would move the default plot.
- **The route list is always three rows.** The next-window row is display only
  and shows **—** when the route plotted. Do not make it selectable: the future
  departure (5c) needs the clock, waiting and `Begin` designed first.
- **Selecting a row publishes a plan but never frames the camera.** The plot
  owns the one camera move; a row click during a comparison must not yank the
  view.
- **The cheapest row is built on selection, not on the plot.** `RouteBuilds`
  must stay zero after a plot; a cheapest build on the plot would move the
  measured default cost.
- The six-route benchmark has **no Jupiter departure** case, so 5b's gate is
  the flight, presentation and smoke suites plus the matrix.
- A fresh worktree has no `.venv`. Point `PYTHON` at
  `/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python`.
- Do not push or merge `main` until the person testing confirms the result.

Start from [the plan](Docs/production/route-options-plan.md),
[the design bundle](Docs/index.md), and
[the working agreement](Docs/working-agreement.md).
