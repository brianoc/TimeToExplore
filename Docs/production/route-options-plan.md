---
type: Plan
title: "Route options: refusal-gated transfers and player route choice"
description: A phased plan to turn refused planet-to-planet plots into classified refusals, a second burn that can accelerate, a geometry-aware floor seed, a prograde long-way branch, a powered giant-planet departure, and a small player-facing route choice — all gated on the refusal path so no successful plan or common plot moves.
tags: [plan, planning, navigation, routes, performance, departure, clearance]
status: ready
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T12:54:11Z }
---

# Goal

Make every refused planet-to-planet plot either plot a certified route or explain
why it cannot, and let the player choose between the fastest, the cheapest, and
the next-window route. The common plot path must not get slower, and every plan
that plots today must keep its duration, delta-v, and seams.

The starting evidence is the
[planet-to-planet plot matrix](/technical/planning-performance.md#the-planet-to-planet-plot-matrix-2026-11-27):
10 pairs plot at 0.3 g, 21 at 1 g, and 25 refuse at both. The refusals are not one
bug. They are four classes behind two messages:

| Class | Count | First message | What it needs |
|---|---:|---|---|
| Jupiter thrust | 7 | the escape climb or the brake wants the whole trip | a departure model that can climb in days, not months |
| Short-way geometry | 17 | no prograde short-way Lambert transfer | a window seed, a long-way branch, or an honest next-window report |
| Second burn can only brake | several | the coast arrives slower than the target's frame | a second burn that may accelerate |
| Approach / climb gates | several | the approach conic cannot reach the ceiling; the break alone needs the trip | separate solver fixes |

The inward subset is seven failures: four are Jupiter thrust, `Mars → Earth`
misses its window by a few days, `Neptune → Venus` has a window at 186 d, and
`Uranus → Saturn` waits about 1,423 d. Most of the 25 are outward, so the route
model must cover both directions rather than treat "inward" as the special case.

# What was measured

All at JD 2461359.5, conic capture, plain .NET Release harness, using
`tools/dotnet-bench.sh --probe-from … --probe-to … --probe-days … --probe-level …`.

| Case | Result |
|---|---|
| `Mars → Earth` 54 d | refused, transfer angle 5.7° |
| `Mars → Earth` 60 d | **feasible**, 71,563.4 m/s coast delta-v |
| `Mars → Earth` 90 d | feasible, 46,826.6 m/s |
| `Mercury → Venus` 35 d | refused: *the coast arrives slower than the target's frame, so the crossing needs an acceleration rather than a brake* |
| `Neptune → Venus` 186 d, 1 g | **feasible**, 979,623.1 m/s |
| `Earth → Saturn` 400 d | refused, transfer angle 37.2° |
| `Earth → Saturn` 1,200 d | refused: *the approach conic cannot reach the handover ceiling* |
| `Jupiter → Earth` 200 d, 1 g | refused: *the chosen 16.000 km/s escape climb needs 233.99 d, and the trip leaves 199.91 d* |
| `Jupiter → Earth` 400 d, 1 g | refused: *the break alone needs 399.91 d at the 9.700 m/s² level* |
| `Jupiter → Earth` 800 d, 1 g | refused: *the break alone needs 799.91 d* |

The floor seed is `2.2√(d / 9.81)` — about **2–17 d** — and the growth loop adds
twelve 20% steps, so it tops out at **20–154 d**. The next prograde-short window
for the 18 coast routes is **26–17,000 d**, and 13 of 18 are more than ten times
that cap. More growth steps cannot reach them.

The Jupiter numbers expose two separate faults:

* the **ballistic escape conic** to Jupiter's sphere of influence is genuinely
  about 200 d at a 16 km/s excess, and the split grid stops at 16 km/s;
* the **break solver** rotates its endpoint with the parking orbit
  (`BreakEndpoint`), so a very long break wraps around the planet and its peak
  never falls below the drive. At a whole-trip cap it returns the cap, which is
  why the message says the break alone needs the whole trip.

The second number is a solver artifact. The first is real physics for a
*ballistic* climb and the reason a torch ship should not use one at a giant
planet.

# Design rules

1. **Refusal-gated.** Every new branch runs only after a build has returned a
   refused plan. The successful short-way deceleration path, its seed, its
   tolerances, and its gates do not change. This is the only way to promise no
   slowdown without measuring every route.
2. **Typed refusal, not string matching.** The planner returns a `CoastRefusal`
   (geometry, brake direction, approach, climb, thrust, time) beside the existing
   human-readable reason. The UI keeps the sentence; the search branches on the
   enum.
3. **A route is a candidate, not a switch.** A candidate is a departure date, a
   coast branch (short way or long way), and a second-burn sense (brake or
   accelerate). The planner generates a small set, builds each as a certified
   plan, and ranks them. The default candidate remains the current result.
4. **The answer is certified.** The new branches are search and candidate
   generation. Every published plan still integrates the summed field, measures
   clearance, and closes the 1 km / 1 m/s chain.
5. **Clearance is a gate, not a metric.** `IsFeasible` currently checks only
   thrust. The long-way arcs pass within 0.01–0.09 AU of the Sun and some within
   a few solar radii, so a minimum-clearance rule is a correctness prerequisite,
   not polish.
6. **One worker first.** The existing background planner is one managed worker
   with latest-wins semantics. Build candidates sequentially on it first;
   parallelise only after the sequential candidate set is measured too slow.

# Phases

Each phase ships on its own branch and its own gate. A phase that moves a plan
must update the anchors in [Testing and verification](/technical/testing.md);
the existing six routes and the six fixed-duration delta-v anchors are the
regression fence.

## Phase 0 — typed refusal and diagnostics

**Goal:** make the refusal path branchable without changing a plan.

* Add `CoastRefusal` to the Simulation assembly and a property on
  `BuildResult` and `TrajectoryPlan`. Map the six existing reason families to
  it: `ShortWayGeometry`, `BrakeDirection`, `Approach`, `Climb`, `Thrust`,
  `TimeBudget`, plus `None`.
* Keep `InfeasibleReason` exactly as it is for the HUD and the flight report.
* Add a `--probe` line that prints the refusal class, the transfer angle, the
  available time, and the climb time, so the matrix and the probes classify a
  route without parsing prose.
* No search behaviour changes.

**Tests:** one fixture per refusal family asserting the class and the sentence;
`tools/test_dotnet_bench.py` for the new probe field.

**Gate:** `tools/check.sh --changed` (core/flight mapping).

**Exit:** the 25 refusals classify into the table above, and every existing plan
is bit-identical.

## Phase 1 — the second burn can accelerate

**Goal:** close the `BrakeDirection` refusals with a certified plan.

* Gate on `CoastRefusal.BrakeDirection` only. The existing deceleration check at
  `TripPlanner.cs` stays the default.
* Give the second burn a free direction and a second seed basin (the retrograde
  seed is wrong for a prograde burn). The burn already supports a fixed direction
  and a non-retrograde mode; the change is in the pin’s start state and the
  profile’s guard, not a new arc type.
* Report the second burn as a **second burn** when it accelerates, and keep
  “brake” when it decelerates. Update the flight report and the legend.
* Add a typed `SecondBurnSense` to the plan for the report and the diagnostics,
  not for the route list.
* The variant is **automatic**: the profile stays burn–coast–burn, but its second
  burn may accelerate when the deceleration check fails. It is not a player
  choice and never appears as a separate route row.
* Keep the variant out of `PlanFastest`’s default until it is measured; Phase 1
  can expose it through `PlanAtDuration` and the matrix first.

**Tests:** `BurnCoastBurnTripPlannerTests` for a prograde second burn closing the
chain, the deceleration path unchanged, and the peak/clearance measured;
`FlightReportTests` for the wording; the matrix for `Mercury → Venus` and
`Mercury → Earth`.

**Gate:** `tools/check.sh --changed --deep` (planner maths), plus the matrix.

**Exit:** `Mercury → Venus` at a short window plots a certified plan; every
existing anchor is unchanged.

## Phase 2 — geometry seed and next-window report

**Goal:** stop missing a window that is days away, and tell the player the date
when it is years away.

* On `CoastRefusal.ShortWayGeometry`, scan the target’s heliocentric longitude at
  candidate arrival dates — one `ComputeState` per sample, about 64 over one
  target period, forward from the current estimate — for the next date when the
  short arc is prograde (target 0–180° ahead).
* Seed the existing bracket at that date times a small margin (the probe shows
  54 d refuses and 60 d plots, so the crossing itself is not enough), then run the
  normal growth, walk-down, and bisection.
* Add `NextWindowJulianDate` and `NextWindowKind` to the refused plan. The HUD
  note says “next short-way window: <date>” and does **not** promise a plan; a
  “wait and plot” action is Phase 5c.
* Do not scan on the successful path. The first probe is already paid; the scan
  runs only after it refuses for geometry.

**Tests:** `Mars → Earth` seeds at ~60 d and plots; `Neptune → Venus` seeds at
~186 d and plots; a route whose window is beyond the cap still refuses with the
date; every existing floor unchanged. Add a unit test for the scan on a synthetic
two-body geometry.

**Gate:** `tools/check.sh --changed --deep`, plus the matrix.

**Exit:** the short-wait geometry routes plot, and the long-wait ones report a
date instead of a bare angle.

## Phase 3 — prograde long-way branch

**Goal:** offer “the other way around” as a certified candidate, without changing
the short-way default.

* Add the **prograde long-way** branch to `LambertSolver` (0–360°, one
  zero-revolution arc). This is not a retrograde orbit: the ship still moves
  prograde about the Sun, but the arc sweeps the long way. A true retrograde
  route is a different maneuver and stays out of scope.
* Try it only when `SolveShortWay` rejects the geometry, and only when the
  resulting conic clears the Sun by the agreed margin. The solver returns the
  branch and its transfer angle; the coast builder uses it exactly as the short
  way.
* Add `MinimumSolarClearanceM = 0.05 AU` and reject a candidate below it as a
  hard gate. The planner’s `IsFeasible` must consult the new clearance gate for
  every arc, not only for the long way.
* Rank the long-way candidate against the short way and the next window by
  flight time, delta-v, clearance, and feasibility. It is a candidate, not the
  default.

**Prototype first:** measure the long-way at 400 d for the 18 routes and record
the perihelion and the total delta-v. If the clearance floor rejects most of
them, the phase reduces to the next-window report and the branch stays as a
research entry point.

**Tests:** `LambertSolverTests` for the long-way solution, the 180°/360° guards,
and the propagation onto `r₂`; `BurnCoastBurnTripPlannerTests` for a long-way
plan, a solar-impact rejection, and the short-way default unchanged; the matrix
for the outer-target routes.

**Gate:** `tools/check.sh --changed --deep`, the matrix, and a benchmark run for
the routes that gain a candidate.

**Exit:** the outer-target routes either plot a long-way candidate with a stated
clearance or report the next window; no existing plan moves.

**Outcome (2026-11-28): measured and rejected at the stop condition.** The
prototype in
[the long-way research note](/technical/planning-performance.md#the-long-way-prototype-measured-and-rejected-2026-11-28)
solved the 400 d long-way arc for the 18 coast routes. The **0.05 AU** floor
rejects **13 of 18** on the conic perihelion and **9 of 17** on the arc's own
minimum, and it gets worse at the shorter durations the floor search probes
(12 of 14 at 200 d). No `SolveLongWay`, no clearance constant and no gate change
shipped. **Phase 2's next-window report is the phase's whole contribution**, and
the branch stays a research entry point. Phase 4 and 5 are unaffected.

## Phase 4 — the Jupiter departure

**Goal:** stop flying a 200-day ballistic climb out of a giant planet.

This phase starts with a diagnosis, not a chosen fix. Three candidates, in order
of size:

1. **Clamp the break duration** to a fraction of the parking orbit’s period so
   the break solver cannot wrap the endpoint around the planet and return the
   trip cap. This is a solver correctness fix and is needed whichever departure
   model wins.
2. **Extend the split grid and cost it with the climb time.** The current grid
   stops at 16 km/s; a 50–100 km/s excess can shorten the ballistic conic to days.
   A time-aware candidate must fit the trip and be ranked by delta-v **subject to**
   the time budget, not by delta-v alone. This is the smallest change that can
   make Jupiter plot.
3. **A powered climb.** Replace the break + ballistic conic with a finite burn
   through the sphere of influence for giant planets. This is the physically
   correct model for a torch ship and the largest change; it needs its own
   concept and ADR.

Decision: diagnose the break cap, then try (2) first. The grid extension reuses
the split’s rank-only cost and does not change the Earth/Mars departures, where
the 16 km/s cap is already enough. A powered climb (3) is the fallback if the
grid cannot make Jupiter plot; it would need its own concept and ADR.

**Tests:** a Jupiter climb fixture with the break duration below the parking
period, a time-aware split choosing a larger excess, and the Earth/Mars anchors
unchanged. The matrix’s Jupiter row is the exit measurement.

**Gate:** `tools/check.sh --changed --deep` plus the matrix.

**Exit:** at least one Jupiter departure plots at a stated level, or the phase
records why a powered climb is required and stops for the decision.

**Outcome (2026-11-28):** the exit was not met and the phase stopped. The
Jupiter refusal is now an honest `Thrust` with a break bounded to half the
parking period instead of a whole-trip `Climb`; the grid was not extended
because the break fails before the conic. The conic parking orbit at 80,400 km
sits in 19.6 m/s² against a 9.7 m/s² drive. See [Planning
performance](/technical/planning-performance.md#the-jupiter-departure-diagnosed-and-the-grid-is-not-the-lever-2026-11-28).
A powered climb or a drive-ceiling parking orbit is the decision before Phase 5.

### Phase 4b — the powered climb (approved fallback)

The person approved the **powered climb** at the Phase 4 stop. Built as a second
departure model beside the ballistic one: one finite burn, prograde along the
instantaneous velocity, integrated through the summed field from the parking
state to the departure handover ceiling, with its duration the radius crossing
and its end state starting the existing departure burn. It runs only after the
ballistic build refuses for want of thrust, only when the drive is weaker than
the local gravity at the parking radius, and only at **1 g or above**; every
body the break can lift and every station keeps its shipment. The ballistic
refusal stands unchanged beside it.

**Outcome (2026-11-28):** met. `Jupiter → Earth` at 1 g, 200 d **plots and
certifies** — 200.00000 d, 1,936,522.2 m/s, 9.7000 m/s² peak, 8 arcs, 319 km —
with a 1.1457-day climb to the ceiling. The matrix goes from **36 plots / 20
refusals** to **39 / 17**; three Jupiter cells flip at their existing 1 g retry
and no other cell moves. The model is in [The powered
climb](/simulation/powered-climb.md), the decision in
[ADR-028](/decisions/adr-028-powered-climb.md), and the measurement in
[Planning
performance](/technical/planning-performance.md#the-powered-climb-2026-11-28).
The drive-ceiling parking orbit was rejected as a separate arrival decision.

## Phase 5 — route choice

**Goal:** let the player choose between a fast, a cheap, and a next-window route,
without making the default plot slower or moving its plan.

### 5a — the candidate model and cache

* Introduce `RouteCandidate`: departure Julian date, coast branch (short/long),
  second-burn sense (brake/accelerate), and a label.
* `TripPlanner` gains a candidate entry point that builds one candidate and a
  small generator that returns the set: the current short-way plan, the long-way
  candidate when the geometry allows it, the second-burn candidate when the
  brake direction refuses, and the next-window candidate when the window is
  reachable.
* `FlightSession` keys the window and retime caches by the candidate as well as
  the existing inputs. The pin seed is per candidate; a long-way seed must not
  seed a short-way plan. The prefetch is per selected candidate.
* The **default selection is the current `PlanFastest` result**, so a player who
  ignores the list sees no change.

**Outcome (2026-11-28): shipped with the decided shape.** `RouteKind`
(`Fastest`, `Cheapest`, `NextWindow`), `CoastBranch` (`ShortWay`, `LongWay`),
`RouteCandidate`, and the UI-facing `RouteOption` are in
`Assets/Scripts/Simulation/RouteCandidate.cs`. The set is **fastest, cheapest,
next window** — the decisions above — so the long-way and second-burn candidates
are not rows: Phase 3 rejected the long-way branch, and Phase 1's accelerating
burn stays the automatic fallback inside a candidate. `TripPlanner.PlanCandidate`
builds one row's plan (`PlanFastest`, or a certified `PlanAtDuration` at the
window's slow end), and `TripPlanner.RouteOptions` generates the list: fastest
always, cheapest always but unbuilt, next window always but display only (the
refused fastest plan fills its date). `FlightSession` holds the selection, publishes
the cheapest plan on the background worker when it is selected, keys the window,
retime and pin-seed caches by the candidate geometry (branch and second-burn
sense) beside the existing inputs, arms the prefetch from the selected row, and
makes every selection bump the generation so latest-wins covers the row as well
as the request. The plot still publishes the start trip and pays for no cheapest
build. **No plan moved**: `tools/dotnet-bench.sh --matrix --runs 1` is
**39 plots / 17 refusals** with every cell's floor, window, delta-v and class
identical, and `tools/bench.sh`'s phases did not rise: the three Earth plots
are 0.0%, +0.9% and +0.8% against the committed baseline, and every same-tree
phase fell by 0.5–8% (machine drift between the two runs, with no rise anywhere).
5b owns the panel.

### 5b — the UI

* The details panel gets a compact route list — fastest, cheapest, next window —
  with flight time, delta-v, and the departure/arrival dates. The selected route
  drives the trajectory line, the slider, and `Begin`.
* The second-burn variant is **not** a row. It is how the fastest or cheapest
  candidate is built when the brake-direction refusal fires, and the report
  labels the second burn by its sense.
* A route that is refused shows its class and the next-window date, not a blank.
* The slider’s window belongs to the selected candidate; switching candidates
  re-solves the window for that candidate. Today every row shares the target’s
  window, so a switch keeps the same range and moves only the trip.
* Keep the default plan’s camera and HUD behaviour unchanged.

**Outcome (2026-11-28): shipped.** The details panel carries a three-row list
between the body rows and the trip-time control, and grows by its height:
**Fastest**, **Cheapest**, and **Next window**, each with flight time, delta-v,
and departure/arrival dates. The fastest row carries the **plan the plot
publishes** — the start trip — not the window's `PlanFastest`, so the selected
row, the trajectory, the slider, the report, and `Begin` agree; `PlanFastest`
stays the slider's left end. The cheapest row builds on selection and shows
**Building…** until it lands; the next-window row is disabled and shows its date
on a refused route. Rows are real buttons that call `SelectRoute` and never move
the camera. The list is always three rows so the panel keeps one shape. Tests
are in `SolarSystemHudTests` and `BootstrapSmokeTests`, and
`RouteListCaptureTests` writes `Screenshots/route-list.png`. The matrix and the
six-route bench did not move: **39 plots / 17 refusals**.

### 5c — future departure (deferred)

A next-window route departs in the future. The ship waits in orbit, the session
advances the clock to the departure date, and `Begin` starts the flight there.
The cache key already carries the departure date, but `FlightSession`, the HUD,
and `Begin` assume “now.” This needs design thinking about waiting, the clock,
and what `Begin` means at a future date. Do **not** build it in this plan; the
next-window candidate can be displayed without making it selectable.

### 5d — parallelism (sequential first)

The existing worker is one managed thread. Build the candidate set sequentially
on it first; the candidate set is small and the long-way/geometry candidates are
cheap, so the certified builds dominate. Parallelism is a later optimisation and
is **not** part of this plan. If it is ever justified, use a fixed pool of two,
each with its own `TripPlanner` and `GravityField`, a shared immutable catalogue,
and a latest-wins merge on the main thread. Do not let a prefetch or a candidate
from one route seed another.

**Tests:** `FlightSessionTests` for a selected candidate, cache separation,
prefetch per candidate, latest-wins with two candidates, and the default equals
today’s plan; `SolarSystemHudTests` for the list, the selection, the slider, and
`Begin`; `BootstrapSmokeTests` for the frame loop.

**Gate:** the flight, presentation, and smoke categories, plus `tools/bench.sh`
and the matrix.

**Exit:** the player can choose among the routes; the default plot is
bit-identical to today; the matrix’s refusal count falls and every cell that
plotted today still plots the same plan.

# Order and dependencies

Phases 0–2 are the smallest shippable slice and should land first. Phase 3
depends on Phase 0 (typed geometry) and the 0.05 AU clearance gate. Phase 4 is
independent of 1–3 but shares the split; do it when the Jupiter plot is the
priority. Phase 5 depends on 2–4 for the candidates it offers; the second-burn
variant is not one of them. Its cache and UI work can start after Phase 2.

# Verification

* Planner maths: `tools/check.sh --changed --deep` (about thirteen minutes).
* A substantial merge: a bare `tools/check.sh` (about sixteen minutes).
* Every phase: `tools/dotnet-bench.sh --matrix --runs 3` before and after, with
  the successful cells compared plan-for-plan and the refusals compared by class.
* The six-route benchmark: `tools/bench.sh` before and after, re-recorded only
  when a floor or a route changes.
* Anchors that must not move unless a phase says so: Mars 7.16751 d, Venus
  4.20901 d, Uranus 37.00540 / 28.18209 d, the six fixed-duration delta-v
  anchors, and the six existing windows.
* New anchors to record: `Mars → Earth` 60 d, `Neptune → Venus` 186 d, the
  Jupiter departure, and the Earth → Saturn long-way or next-window result.

# Risks

* **Clearance.** The long-way arcs are solar-grazing. The 0.05 AU floor is a hard
  gate; if the prototype shows it rejects most routes, report that and do not
  ship the branch rather than loosening it silently.
* **The Jupiter break is two faults, not one.** Clamping the break cap may remove
  the false 400-day message but leave the genuine 200-day ballistic climb. Do not
  declare Jupiter fixed until the matrix plots it.
* **Second-burn cost.** A prograde second burn can be much more expensive than a
  wait or a long way. It is an automatic fallback when the deceleration path
  refuses, not a route row; the report must label it and show its delta-v.
* **Cache and session scope.** Multiple candidates touch the window cache, the
  retime cache, the prefetch, the seed, the selection, the slider, and `Begin`.
  Keep the default candidate identical and add the rest behind the selected-route
  state.
* **Parallelism.** A second worker needs its own planner and field, a shared
  immutable catalogue, and a merge rule. Do not start there.
* **Scope.** The route-choice UI can absorb the whole job. Ship the planner
  capability with a diagnostic surface first, then the list.

# Decisions

Settled 2026-11-27:

1. **Solar clearance:** **0.05 AU** is a hard gate for long-way candidates, and
   the planner’s feasibility check consults it for every arc.
2. **Jupiter departure:** diagnose the break cap, then **extend the split grid**
   with a time-aware cost. A **powered climb** is the fallback if the grid cannot
   make a Jupiter departure plot; it would need its own concept and ADR.
3. **Second burn:** a **variant of burn–coast–burn**, used automatically when the
   brake-direction refusal fires. It is not a player choice and not a route row.
4. **Route list:** **fastest, cheapest, next window**.
5. **Future departure:** **deferred**. It needs design thinking about waiting,
   the clock, and `Begin`; the next window can be shown without being selectable.
6. **Parallelism:** **sequential first**. Parallel workers are not part of this
   plan.
7. **The Jupiter departure (Phase 4b, 2026-11-28):** the **powered climb**, a
   second departure model for a body whose gravity exceeds the drive. It is
   refusal-gated, limited to 1 g and above, and leaves every other plot in
   place. The drive-ceiling parking orbit was not taken; it is a separate
   arrival decision. See [ADR-028](/decisions/adr-028-powered-climb.md).

Still open, and to be settled by measurement or a later decision:

* Whether the powered climb is needed after the grid extension is measured.
  **Settled 2026-11-28:** the grid cannot fix it and the powered climb is
  required; see Phase 4b and [ADR-028](/decisions/adr-028-powered-climb.md).
* The route-list’s exact HUD shape (list, tabs, or a cycle control). **Settled
  on the build shape:** the cheapest and next-window plans are built **on
  selection**, not eagerly; the plot builds only the fastest row it already
  solved (Phase 5a).
* The future-departure design (waiting, warp, `Begin`, cache).

# Not in this plan

* True retrograde orbits, multi-revolution Lambert arcs, and a stronger drive.
* A full route browser with charts, filters, or saved routes.
* Changing the successful short-way plan, its seed, its tolerances, or its gates.
* Making the long way or the prograde second burn the default.
