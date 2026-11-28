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
  generates the set: fastest always (the window's `PlanFastest` result),
  cheapest always but unbuilt, next window only when the refused fastest plan
  carries a date. `FlightSession` exposes `SelectedRoute`, `RouteOptions`,
  `IsRoutePending` and `SelectRoute(RouteKind)`. The plot still publishes the
  start trip and selects `Fastest`; selecting `Cheapest` queues one certified
  `PlanAtDuration` at the window's slow end on the worker and publishes it;
  `NextWindow` returns false and builds nothing. The window, retime and pin-seed
  caches are keyed by the candidate geometry (branch and second-burn sense)
  beside the existing inputs, the prefetch is armed from the selected row, and
  every selection bumps the generation so latest-wins covers the row. The six
  route rows are not a UI: [The route list](Docs/technical/flight-session.md#the-route-list)
  is the session's contract for 5b.

## Next

**Phase 5b — the route-list UI.** The details panel gets a compact list —
fastest, cheapest, next window — with flight time, delta-v and the
departure/arrival dates, reading `FlightSession.RouteOptions`, showing
`IsRoutePending` while a row builds, and calling `SelectRoute` on a click. The
selected row drives the trajectory line, the slider and `Begin`; a refused row
shows its class and next-window date; the second burn is never a row; switching
rows keeps the camera off the default plot. Then 5c (future departure) stays
deferred. The plan and its gates are in
[Route options](Docs/production/route-options-plan.md#phase-5--route-choice).

## Verify

- Branch gate this step:
  `PYTHON=/Users/brian.oconnor/Personal/TimeToExplore/.venv/bin/python tools/check.sh --changed --deep`
- Last result: **passed in 1267 s** (2026-11-28). The diff selected the EditMode
  `flight;deep;presentation;smoke` suite: **588 tests, 0 failed, 0 skipped**,
  and the run ended with `All checks passed`. The fast gates passed too (OKF
  bundle: 60 concepts, 0 warnings, 0 errors).
- Matrix: `tools/dotnet-bench.sh --matrix --runs 1` → **39 plots / 17 refusals**,
  identical to the Phase 4b record in every cell's level, floor, window,
  delta-v, refusal class and next-window date.
- Bench: `tools/bench.sh` on the same tree either side of this branch
  (`9af9e2e` → this commit), median of three. Every plot, retime and prefetch
  phase is 0.5–8% **lower** after the change; the three Earth plots are 0.0%,
  +0.9% and +0.8% against the committed baseline, and the drag counts are
  identical (0 built, 8 from cache, 2 prefetched).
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
- **The plot still publishes the start trip, not the fastest row's plan.** The
  fastest row carries the window's `PlanFastest` result; the published preview
  is eight slider steps slower. That is the existing cost and camera contract —
  do not "align" them by publishing the minimum.
- **`SelectRoute(Fastest)` publishes the window plan**, which is the minimum.
  A fresh plot leaves the start trip in place because it never calls
  `SelectRoute`.
- **The candidate geometry is in every cache key.** A plan is stored under the
  second-burn sense it settled on, so an accelerating plan is deliberately not
  read by a braking candidate; re-selecting a row that fell back therefore
  rebuilds. Do not key by the requested sense only.
- **The next-window row is display-only.** Do not make it selectable: the
  future departure (5c) needs the clock, waiting and `Begin` designed first.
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
