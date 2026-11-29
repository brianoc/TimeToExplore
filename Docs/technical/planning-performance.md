---
type: Architecture
title: Planning performance
description: The two-tier planning model — a fast search-only gravity model in front of the unchanged full-field plan and flight — the 5% thrust screen, the floor and retimed-plan caches, the latest-wins background planner (retimes, route plans, selected route rows, and the slider's prefetched neighbours), the per-candidate cache key, the warm-started pin, Begin flying the fresh preview, the planet-to-planet plot matrix, the 112-row powered-route comparison table, and the powered-seam probe on the refused short-way crossings.
tags: [technical, performance, planning, navigation, async]
status: draft
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-29T12:40:00Z }
---

# The problem

Selecting **Burn-coast-burn** at the epoch froze the nav computer for about
**36 s** at Mercury / 1 g and several seconds at Mars / 0.3 g. Profiling one
`Plan()` found the cost was not the maths of the profile but the **gravity
field**: the break search sampled the quintic at 64 points per probe, and
`GravityField.Prepare` recomputed the ephemeris of every catalogue body (137) at
each point. 5,517 break-peak probes per plan at 4.88 ms each was 26.9 s, 74% of
the call. A direct `PlanAtDuration(8 d)` paid 183 ms for the same reason.

The fix keeps the physics of the plan and the flight exactly as they were and
changes only **what the search uses to steer**. It is described in
[Burn–coast–burn trips](/simulation/burn-coast-burn.md#the-break-search); this
note records the whole shape, its boundary, and the measurements.

**The measurements below are the pre-physical-departure profile's.** They were
taken between 2026-11-20 and 2026-11-21; the departure became a short prograde
break and a ballistic climb on 2026-11-23, which adds one conic solve and a
break bisection per pass and was **not** re-profiled here. The planning structure
and the two-tier boundary are unchanged; the current floors and anchors are in
[Testing and verification](/technical/testing.md#numerical-references-at-the-epoch).

# Two tiers

| Tier | Model | Who sees it |
|---|---|---|
| **Search** | The arc's own central body (`arc.BodyId`) in a body-relative frame: the departure body for the break, the Sun for the heliocentric arcs, the target for capture. The quintic still carries full-field **endpoint** accelerations. A fixed burn is the reference body's two-body burn. | The planner only. It picks a duration. |
| **Plan** | The existing full `GravityField` over the catalogue, sampled as before. Every fixed burn integrates the summed field ([full-field burns](/simulation/powered-leg-floor.md)). | The caller, the nav computer, the trajectory line, and the flight report. |

Step 2 adds a second search quality. A **full-field probe** integrates its fixed
burns through the summed field, so its closure decision is the reported build's,
but keeps a 64-sample departure solve and the cheap probe measurement. It is
still a search input; the certified build remains the result
([step 2](#step-2-the-searches-probes-are-cheap-and-the-answer-is-certified-2026-11-20)).

The boundary is a single rule: **the fast model is a search input and never a
result.** `Plan()` and `PlanAtDuration()` rebuild the chosen duration with the
full field and measure it there, so the returned plan's peak thrust, delta-v,
clearance, seams, and feasibility are full-field numbers. `ShipIntegrator`, the
autopilot, the conic/hybrid capture, and the 0.1 m arrival guarantees are
untouched; the ship is never flown on the search model.

The search curve is deliberately the plan's curve: only the along-arc gravity
subtraction is reduced, and the endpoint accelerations stay full-field. That is
why the reported plans moved by the small amounts in the table below rather
than being re-tuned.

## The 5% screen

A fast estimate must never talk an over-thrust break past the drive. If the
search peak is within `BreakScreenMargin = 0.05` of the search limit
(`MaxAccelerationMps2 * ThrustMargin`, 9.7 m/s² at 1 g — that is, above 95% of
it), the probe is **certified with the full field** instead:

* the field is prepared **once** at the break's start, where the departure body
  and its moons are strongest;
* that selected set is evaluated at the same 64 samples `Measure` uses.

The break only climbs outward, so the prepared set stays a superset of the
bodies that matter along the arc. The certification is the same field the plan
reports, without per-sample catalogue ephemeris. The floor search sits against
the limit, so most of its probes take this branch, not the cheap one; the screen
is a guard, not a licence.

## The floor search and the cache

The true-floor search separates **finding** the floor from **reporting** it.
Every growth, walk-back and bisection probe runs through `Build(..., fast: true)`:
a fixed burn reports its commanded acceleration, a conic coasts, the break is
measured against its own body, the probe burn integrates at 128 samples
(`FastProbeBurnSamples`) with 12 outer passes, and the pinned brake/departure
fixed point stops loosely. Delta-v and clearance are not tracked on a probe.
When the fast answer is refused by the certificate, the search continues above
it with a **full-field probe** (`Build(..., probe: true)`), which integrates the
summed field but solves and measures at probe quality
([step 2](#step-2-the-searches-probes-are-cheap-and-the-answer-is-certified-2026-11-20)).

The bracket is a probe just above the kinematic estimate, a 15% walk-down, and a
bisection to 0.05% (or 30 s). A refused probe is retried 0.2% higher, because
the near-floor basin has narrow non-convergence holes; that retry is the
search's real resolution. The candidate is rebuilt at certified quality with the
full field before it leaves the planner; if the certificate refuses, the search
continues above it and at most three certificates are spent before the last
refusal is reported with its reason. The closure gate is unchanged: 1 km of
position and 1 m/s of velocity. The bracket bounds the scatter, but the common
path no longer pays a continuation: after step 3 every measured case certifies
on its first certificate with **zero** full-field probes, so the bracket's width
buys no time
([step 4](#step-4-the-bracket-was-not-needed-2026-11-20)).

`FlightSession.WindowFor` caches the floor plan and the trip-time window per
`(departure date, target, burn level, cruise style, arrival style)`. A repeat
plot reuses both; a changed departure date, or a place/teleport, clears the
cache. This is what makes a repeat selection free rather than merely fast.

The retimed plans are cached as well, keyed by the same window inputs plus the
requested flight time. A finished background build is stored even when a newer
ask superseded it — the plan is still the right answer for that duration, and it
is exactly the work a returned handle would otherwise repeat. Each entry also
keeps the pin seed its plan settled on, so the next build at a neighbouring
duration starts warm ([warm-starting the pin](#step-3-warm-starting-the-pin-2026-11-24)).
The trip-time handle is **64 integer steps** across the window, so each step is
a distinct trip and exactly one cache slot. The newest **sixty-four** per window are kept,
and a repeat ask is matched when it lies within **0.2% of the window**: that
absorbs the small difference between a requested step and the plan's own total,
while a neighbouring step is about 1.6% away and properly builds. A plan is
about **50 KB**, dominated by the departure burn's and brake's 512-sample
interpolation tables at 24 bytes a sample, so the bound is about **3 MB per
window**. Both the synchronous `SetPreviewDuration` and the slider's
`RequestPreviewDuration` read the cache before queueing work, and a hit is
published directly, so a duration the player has already waited for costs a
dictionary lookup instead of another multi-second build. The cache shares the
window's lifetime: a changed departure date, a place/teleport, or clearing the
windows drops it.

## What is not shared between routes

The break is not a reusable prefix. A route's escape ray, departure-burn
duration, coast, and brake are one fixed point: the reference coast is built at
the requested total, the break is placed on the ray that coast needs, and the
brake is integrated backwards from the arrival the same total puts the target
at. Move the slider and the target has moved, so the ray and both burns move
with it; reusing the break would fly a route the coast no longer joins. The
departure body, its clearance sphere, and the handover bands are cheap and are
recomputed rather than carried between builds.

The cache is therefore the reuse: a whole retimed plan at a step costs a
dictionary lookup, and the window's floor plan and maximum are solved once. The
next lever is not sharing arcs but **warm-starting the outer
break/brake/departure fixed point** with a neighbouring plan's durations and
directions, which cuts the passes without changing the converged plan. Step 3
took it, and it pays on the retime and not on the plot
([warm-starting the pin](#step-3-warm-starting-the-pin-2026-11-24)).

# The background planner

The planner runs background builds for **retimes** and **route plans**:

* A retime is one full-field `PlanAtDuration` build (95–125 ms at the epoch),
  which is over the 33 ms threshold the plan set for staying synchronous.
* A first plot is the floor search (`Plan`) plus the window probes — the
  1.28–3.03 s freeze the editor's first `Plot()` used to produce — and a
  style, cruise-profile or burn-level change is the window floor plus one
  full-field build when the player kept a longer flight time.

Both run on **one managed worker thread** with latest-wins semantics:

1. Moving the slider calls `FlightSession.RequestPreviewDuration(seconds)`. It
   clamps the duration to the preview window, stores it as the newest request
   with a generation number, pulses the worker, and returns. The frame does
   not wait.
2. The worker builds the plan with its **own** `TripPlanner` and `GravityField`.
   Each request carries one `PlannerSettings` snapshot, taken from the session's
   planner on the requesting thread and applied to the worker's planner before
   the build, so the session planner and the worker's planner cannot disagree on
   a tolerance or sample count. The arrival style, burn level and departure
   model stay on the request itself, and the diagnostics stay on the thread that
   attached them.
   The simulation's field keeps a prepared active set and stays on the main
   thread; the worker reads only the catalogue (elements and `ComputeState`),
   never `FlightSession`'s `_gravity`, the integrator, or the autopilot.
   A selection's warm-up goes through `FlightSession.PrimeAsync`, which is the
   same build as `PlotAsync` but leaves the result in a slot nothing reads; the
   style and
   burn-level changes go through `SetArrivalStyle` and `SetBurnLevel` — the same
   request queue.
3. A build that finishes after a newer request arrived is discarded, and the
   newest request is built next. A drag therefore never queues work behind
   stale plans; a plot of another target, a rebuild or a style change also
   makes the outstanding builds stale, so the newest ask wins across the
   pipelines. A repeat plot of the target already queued or building is the
   same ask: it is dropped rather than queued, and a Plot click that arrives
   while a warm-up is building continues that build and reveals its result, so
   a selection and the click behind it share one solve.
4. `TryApplyCompletedRetime` publishes under the request lock, checked against
   the generation. `SolarSystemBootstrap.ApplyRetimeIfReady` is pumped once per
   frame by the HUD and hands the plan to the trajectory line and the report on
   the main thread. `SolarSystemBootstrap.ApplyPreviewIfReady` pumps the
   preview pipeline the same way and redraws the route — a preview publishes
   on screen when it is ready, and a retime never moves the camera or the
   route.

The previous **full-field** preview stays on screen until the replacement
lands. `PendingPreviewSeconds` keeps the handle and its label on the player's
ask rather than snapping back to the older published plan. Nothing fast is
ever shown.

`SetPreviewDuration` remains the synchronous, deterministic path for tests and
callers that need a plan immediately; it builds the identical plan and cancels
any outstanding background request so it cannot be overwritten.

## Lifecycle

`FlightSession` is `IDisposable`. `Dispose` sets the stop flag, drops the queue,
pulses the worker, and joins it for up to `RetimeJoinMilliseconds` (5 s); the
bootstrap disposes the session in `OnDestroy`. A disposed session refuses new
requests, and the worker checks the stop flag before publishing, so no thread
can touch a discarded plan. Plain managed thread only: no JobSystem or Burst.

# Measurements

At the epoch (2026-11-15, JD 2461359.5), Gateway departure, conic capture, on a
throwaway profiling copy under `.cache` (never committed):

| Quantity | Mercury 1 g | Mars 0.3 g |
|---|---:|---:|
| `Plan()` before | 36.2 s | 8.9 s |
| `Plan()` after | **1.44–1.46 s** | **0.85 s** |
| First selection (`Plan` + window + retime) | 1.53–1.78 s | 0.93–0.94 s |
| Repeat selection, same inputs | under 0.1 ms | under 0.1 ms |
| `PlanAtDuration(8 d)`, Mercury | 183 → **95 ms** | — |
| Slider retime (synchronous build) | 93–125 ms | 97–125 ms |
| Background request-to-publish | 99–124 ms | 100–128 ms |
| Handover over the same build | 2–4 ms | 2–3 ms |
| 20 requests at 10 ms (200 ms drag) | 1 plan published, 311 ms from the first | 1 published, 324 ms |

The break-search share fell **8.1×** (26.9 s → 3.3 s), and the floor probe mode
and the pinned convergence removed the rest. The worker's plan equalled the
synchronous plan exactly in flight time, arrival date, peak thrust, delta-v,
clearance, and arc count, so the whole drag published only the newest plan and
the main thread kept its 10 ms cadence.

## What did not change

* **The plans at that step.** Mercury 8 d was 3.02 m/s² and 569.9 km/s, 12.3 d
  1.35 and 379.9, Mars 90 d 0.033 and 45.4. The arrival entry radius moved them
  afterwards to 2.85 / 557.0, 1.30 / 376.9, and 0.033 / 44.4.
* **The floors and the window at that step.** 3.462 d to Mercury at 1 g and
  8.032 d to Mars at 0.3 g; the window was 8.03–24.095 d. They are 3.22 and
  6.74 d and 6.74–20.21 d after the entry change.
* **The seams and the arrival.** Under a millimetre and 1e-5 m/s then; under a
  metre and 3.7 × 10⁻⁴ m/s after the entry change, still well inside the gate.
  The 6.74 d floor flight arrives 0.08 m and 3.7 × 10⁻⁵ m/s on the conic parking
  orbit.
* **The fast-vs-full peak.** +0.18% at 8 d Mercury, +0.41% at 12.3 d, +4.5% on
  the very gentle 90-day Mars break, +0.05% at the Mercury floor — small enough
  that the screen, not the estimate, decides near the limit.

## The full-field burns

The reported plan's fixed burns integrate the summed field, and that was the new
cost floor at step 2. Measured then at the epoch in a .NET harness over the same
sources, with the two-body build it replaced in brackets: a 90-day Mars build
**0.47 s** (0.05 s), the Mercury 8-day build 1.1 s, `Plan()` at the Mars floor
**2.0 s** (0.5 s) and at the Mercury floor 2.4 s, and a slider retime 0.7–1.4 s.
Almost all of it was `GravityField.Prepare`: a full-field burn step re-selected
the active set at every RK4 step, and that evaluates the whole catalogue's
ephemeris. Step 7 measured the cost on builds rather than on steps and cut it by
both levers — the refresh now runs every eighth step and the certified brake pin
stops at 1e-6 m/s — so a fixed-duration build is **2.2–3.7× faster** and a floor
search 2.6–6× faster; the tables are in
[step 7](#step-7-the-levers-measured-2026-11-20). The step-2 plans, floors,
seams, and window did not move ([full-field burns and the powered-leg
floor](/simulation/powered-leg-floor.md)); the step-7 cadence later moved the
Uranus floor by 0.16 d at 1 g and 0.86 d at 0.3 g because it changes the
certified plan the near-floor basin first closes at.

The editor runs the same work several times slower than the harness. In the
Unity suite before step 7 the burn–coast–burn class was a **3-minute** silent
stretch, the near-limit screen sweep (four Mercury builds) ~100 s, the Mars floor
test 69 s, and the whole flight category about 10 minutes, which is why the guard
watches a **twenty-minute** window of log silence. Step 7's after-run is recorded
below.

## One burn–coast–burn build, measured (2026-11-20)

An editor harness on the warm test project, Mars at 0.3 g, Gateway departure,
burn–coast–burn cruise with a conic capture, put hard numbers on the shape of
the cost. A full-field build ran the pinned brake/departure fixed point to its
twelve-pass cap (the certified tolerances were then 1e-7 m/s and 1e-6 s), and
each pass interpolates the brake at 2,048 samples and the departure burn at 512.
That is about **1.2 s per pass, ~15 s per build**. A floor search pays for a
bracket of those builds, so a floor plot was **72 s** and a burn-level change
**80 s**. Step 1 has since cut those two counts — the solve's trial burns to 128
samples and the brake to 512 — and re-solved the coast from the reported burn's
end ([step 1](#step-1-the-builds-own-cost-2026-11-20)).

Two builds in that path were redundant and are gone:

* **The certification the retry repeated.** When the fast floor is optimistic,
  the planner certifies the fast high with one full-field build and then starts
  the full-field search, whose first act was probing that same duration again.
  `SearchFloor` now takes a `tried` map seeded with the certificate (and its own
  probes), so the seeded high is logged with `[cached]` instead of rebuilt. The
  Mars floor test fell from 84 s to **69 s**.
* **A retime that lands on the floor.** `SetPreviewDuration` clamped to
  `PreviewMinimumSeconds` and rebuilt the floor plan that `WindowFor` had already
  solved and stored. It now returns the cached window's plan when the requested
  duration is that plan's duration; a request anywhere else still builds. The
  burn-level case's floor retime fell from 15 s to under 0.1 s.

The same case end to end: **173 s to 121 s** (plot 72 → 56, burn-level change
80 → 64, floor retime 15 → 0), with the floor plan unchanged at 6.737 d, the same
seven arcs, and the same 4.95 m/s² peak.

The **brake sample count is not a free trim.** `BuildBurnCoastBurn` asks for
`FiniteBurnArc.MaximumSamples` (2,048), and the automatic count at the 4 s target
step also clamps to 2,048 for any brake longer than 2 h 17 min. Every measured
brake is 6–29 h (Mercury floor 6.2 h, Mars floor 1 day, Uranus 28.5 h), so
switching to the automatic count would not change any of them. Cutting the cost
means a coarser brake step or a looser pin tolerance, and both change certified
numbers: that is the performance step's decision, not a trim. Step 1 took the
coarser brake step — a fixed 512 samples — kept both tolerances, and re-solved
the coast from the reported burn's end; the measurement is in
[step 1](#step-1-the-builds-own-cost-2026-11-20).

## The Uranus floor and its conservative bracket (measured before step 7)

The floor search's bracket is conservative at the giant planets for a cost
reason, not a physical one. The table below is what **step 6** measured, before
step 7 changed the refresh cadence; the current floors are in
[step 7](#step-7-the-levers-measured-2026-11-20). Measured at the epoch
(2026-11-15) from Gateway in the .NET harness — burn–coast–burn cruise, conic
capture, `TTE_FLOOR=1`, Debug build, the same sources as the suite:

| Case | `Plan()` | Floor | Peak | Direct builds below the floor |
|---|---:|---:|---:|---|
| Uranus, 1 g | **71.1 s** | **33.99769 d**, 2,047.44 km/s | 9.700 m/s² | 33.48773 d closes (5.9 s, 2,081.11 km/s); 33.6577 and 33.8277 d stall at 1.362 × 10⁻⁵ and 1.350 × 10⁻⁵ m/s. On the merged tree the .NET search returns **30.55886 d**, 2,299.29 km/s, seven arcs, and the editor **33.65372 d**, 2,070.02 km/s, eight arcs |
| Uranus, 0.3 g | **59.2 s** | **41.57095 d**, 1,756.59 km/s | 2.942 m/s² | 41.36309 and 40.94738 d close (4.8 s each, 1,767.17 and 1,788.76 km/s); 41.1552 d stalls at 3.039 × 10⁻⁵ m/s |
| Mars, 0.3 g | **27.5 s** | **6.73715 d**, 1,172.48 km/s | 5.137 m/s² | 6.7035 d misses the brake chain by 6,182.2 m / 0.6 m/s, 6.6698 by 1,651.5 m / 0.2, 6.6361 by 9,254.9 m / 0.9; at 6.535 d the break needs 14.2 m/s² |
| Mercury, 1 g | **7.8 s** | **3.21610 d**, 1,765.52 km/s | 9.700 m/s² | 3.1839 d needs a 10.3 m/s² break, rising to 275.0 m/s² at 3.0875 d |

At step 6 the Uranus gap was **0.51 d (1.5%)** at 1 g — 34.00 against 33.49 d
— and **0.62 d (1.5%)** at 0.3 g, 41.57 against 40.95 d; step 7 re-measured both
floors and the 33.49 d probe now stalls, so the current numbers are in
[step 7](#step-7-the-levers-measured-2026-11-20). The lower probes were not
infeasible trips: they are a **pinned-departure stall**. The damped Newton in
`TrySolvePinnedDeparture` cannot improve at the finite-difference resolution, so
the residual stops just above `DepartureSolveToleranceMps = 1e-5` — measured
1.0–3.2 × 10⁻⁵ m/s — and the solve refuses with *"the departure burn cannot be
placed at this trip time"*, leaving the degenerate 176,855 m/s² peak a failed
skeleton reports. Mars and Mercury have no such hole: their low probes fail
honestly on the brake chain or on a break over the drive.

A prototype accepted a stalled solve when `best × coastSeconds ≤ 250 m`, a
quarter of the chain's 1 km gate. It closed the Uranus holes — 33.66 and 33.83 d
became feasible — but each formerly-stalled near-floor build then cost about
**110 s** (the brake and departure burn are **28.8 h** at 2,048 samples), and a
floor search would spend minutes more building feasible plans below the
conservative floor. The hole is therefore a **cost shield**: it rejects those
probes cheaply. The conservative floor is not a purely wrong answer, and
tightening it is step 7's trade, not a free fix.

The window takes its right-hand end from that floor. `MaximumPreviewSeconds` is
3 × the floor. At step 6 that was 34.00–101.99 d at 1 g, and a direct build at
101.99307 d was accepted: seven arcs, 661.35 km/s, a 9.105 h departure burn and a
9.185 h brake, `PlanAtDuration` 2.7 s (the 36 s harness run around it also
reflies both burns under the six alternative steering laws, so that is the
report, not the build). The approach leg and the first-plot work re-measured
the floor, so the window is **33.65–100.96 d** at 1 g and **33.60–100.81 d** at
0.3 g. Direct builds at both maxima are accepted, eight arcs, 668.12 km/s at 1 g
and 674.01 at 0.3 g. The
slider's right end never asks for a refused plan; the current floors and the
re-measurement are in
[the post-close re-measure](#post-close-re-measure-step-4b-merged-2026-11-20).

## Step 7: the levers measured (2026-11-20)

Full-field probes made a first Uranus selection a multi-minute freeze, so step 7
was allowed to trim the burn's cost. Two levers were taken and the third was
measured and rejected:

* **The active set refreshes every eighth RK4 step** — a private
  `FiniteBurnArc.PrepareEverySteps = 8`. `StepFull` prepares at step 0 and every
  eighth step after it and evaluates that set at the four stage times;
  `AccelerationAt` still prepares per query, so the reported acceleration stays
  exact. Eight steps is 32–480 s of burn depending on the arc's sample step.
* **The brake pin stops at 1e-6 m/s** instead of 1e-7. The fixed point's own
  interpolation resolution stalls at about 6.6 × 10⁻⁷ m/s: on the Mars 90-day
  build at 1e-7 the loop never converges and runs its twelve-pass cap, and at
  1e-6 it converges at **pass 8** with the same 6.62 × 10⁻⁷ m/s mismatch. The
  loose stop bounds the brake's start error at about 0.3 m over the longest
  measured brake (82.7 h), far inside the 1 km gate.
* **A coarser brake step was rejected**: the 4 s target step already clamps at
  2,048 samples for every measured brake, so it changes no hot case.

Fixed-duration plans are **identical to four decimals** with both levers on, at
the epoch from Gateway, conic capture (Release .NET, medians of three runs):

| Plan | Δv before → after | Wall before → after |
|---|---|---:|
| Mars 90 d, 0.3 g | 44.3564 km/s (both) | 1.10 → **0.31 s** |
| Mercury 8 d, 1 g | 557.0380 (both) | 1.54 → **0.43 s** |
| Uranus 400 d, 1 g | 182.3393 (both) | 0.98 → **0.40 s** |
| Mars 20 d, 0.3 g | 270.8500 (both) | 1.35 → **0.38 s** |
| Mars 10 d, 0.3 g | 607.8259 (both) | 1.57 → **0.42 s** |
| Uranus 35 d, 1 g | 1984.4479 (both) | 1.41 → **0.63 s** |

The seams stay small. On the Uranus 35-day plan the worst seam after the change
is **0.293 m / 4.2 × 10⁻⁵ m/s** (Capture→Coast) against 4.1 × 10⁻³ m /
1.7 × 10⁻⁶ before, and the 40.71332-day floor plan's worst is **3.07 m /
1.7 × 10⁻⁴ m/s**; both are orders inside the 1 km / 1 m/s chain gate. The
independent-RK4 accuracy check is unchanged: the 80,000 s SOI-crossing burn
against the 20,000-step integration is still **4.12 × 10⁻⁴ m and 6.69 × 10⁻⁹
m/s**, and `FiniteBurnTests.ABurnCrossingTheSphereOfInfluenceCloses` passes.

`Plan()` — the floor search — moved only at Uranus, because the coarser refresh
changes which certified plan the near-floor basin first closes at:

| Case | Floor before → after | Wall before → after |
|---|---|---:|
| Mars, 0.3 g | 6.73715 d (both) | 8.64 → **2.47 s** |
| Mercury, 1 g | 3.21610 d (both) | 2.67 → **1.02 s** |
| Uranus, 1 g | 33.99769 → **34.16041 d** | 22.0 → **3.62 s** |
| Uranus, 0.3 g | 41.57095 → **40.71332 d** | 18.7 → **0.79 s** |

At step 7 the 1 g floor was 0.16 d (0.5%) **more** conservative and the 0.3 g
floor 0.86 d shorter at 1,801.17 km/s. The first-plot work and the approach leg
then re-measured them: on the merged tree the .NET floors are **30.55886 d** and
**40.71332 d**, and the editor's are **33.65372 d** and **33.60438 d** (see
[the post-close re-measure](#post-close-re-measure-step-4b-merged-2026-11-20)).
These are re-measured anchors, not errors: the floor is the first duration the
certified full-field build closes at, and the basin is noisy. `Plan()` is now 2.6–6× faster at Mars, Mercury and Uranus 1 g, and 24× at
Uranus 0.3 g partly because its floor moved.

**At step 7 the 0.3 g floor was a needle**, and that mattered for the slider.
Its .NET plan was certified as feasible at 40.71332 d, and the 1 g floor at
34.16041 d rebuilt normally from a direct request. The 0.3 g one did not: a cold
`PlanAtDuration(40.71332 d)` was refused with *"the departure burn cannot be
placed at this trip time"*, 1.039 × 10⁻⁵ m/s short — 4% over
`DepartureSolveToleranceMps` — because the search's 0.2% retry found a feasible
point only about **40 ms** wide inside a hole that runs to 40.9 d. The returned
plan was still a certified full-field plan and its seams were inside the gate,
but a rebuild at its own duration stalled. The background retime used to rebuild
a floor request and would have published that refusal; it now hands the window's
stored floor plan to the publisher, mirroring `SetPreviewDuration`'s reuse, so a
drag to the left end is free and cannot refuse. Step 1's certified brake now
closes that rebuild (5.1 m / 6.5 × 10⁻⁴ m/s), but the cache reuse still keeps
the drag off the search. The rest of the window keeps the
stored floor plan to the publisher, mirroring `SetPreviewDuration`'s reuse, so a
drag to the left end is free and cannot refuse. Step 1's certified brake now
closes that rebuild (5.1 m / 6.5 × 10⁻⁴ m/s), but the cache reuse still keeps
the drag off the search. The rest of the window keeps the
pre-existing holes (at 0.3 g, 41.6–41.8 d was refused before step 7 too); the
window's right end is a feasible build at both levels.

**The stalled-departure acceptance stays rejected.** Combining this step with
step 6's `best × coastSeconds ≤ 250 m` acceptance collapsed the Uranus floor to
**16.21 d** at 1 g and **25.52 d** at 0.3 g, admitting **5,087 km/s** and
**3,635 km/s** plans: a short coast lets a large residual pass a position budget.
That is worse than conservative. The faster build makes the cost shield cheaper,
but the acceptance needs a residual-scaled rule before it is safe, and it is not
part of this step.

In the Unity suite, `tools/check.sh --tests flight,presentation,smoke` passed in
**379 s** on the warm test project; the same run on a cold cache was **405 s**,
against the recorded **1005 s** at step 4 and **908 s** at step 5. The flight
category alone took **242 s** against the recorded **606 s**. The burn-level
change, the old burn–coast–burn stretch, is now **58.4 s** (123 s at step 5, 166 s
before its trim), the Mars floor test **18.8 s** (68 s), the Mercury floor 10.4 s,
and the longest test anywhere is 59.3 s (the HUD's cruise-profile control), so no
multi-minute silent stretch is left.

## Step 1: the build's own cost (2026-11-20)

The first-plot plan's step 1 makes one **certified full-field** burn–coast–burn
build cheap. The search's logic, its tolerances, the 5% screen, the floor
tolerance, and the 1 km / 1 m/s seam gate are unchanged; what changes is the
resolution the build's own solve integrates at, and the two sample counts that
dominated it.

* **The pinned departure solve's trial burns integrate at 128 samples**
  (`TripPlanner.PinnedDepartureSamples`). That is the solve's resolution, not
  the reported arc's: the damped Newton only has to place the trial burn's end
  velocity on the coast, and 128 samples converge to
  `DepartureSolveToleranceMps` at a quarter of the cost. Both the main pin loop
  and the settle loop pass it.
* **The reported departure burn still integrates at 512** (`Math.Max(512,
  ArcSamples)`), so the arc the caller sees is the resolution it has always had.
* **The coast is re-solved from the reported burn's actual end.** The 128-sample
  trial burn and the 512-sample reported burn end a few metres apart; the
  Lambert solve, the correction, and the conic now start from
  `departureBurn.EndLocalPositionM + sunAtCoastStart` instead of the solve's
  `coastStartPosition`. The position seam is therefore exact, and only the
  velocity seam carries the sample-count difference — metres and milli-metres
  per second, not kilometres.
* **The brake integrates at 512 samples** (`TripPlanner.BrakeSamples`) in
  `BuildBurnCoastBurn` **for the certified build**, replacing the old
  `FiniteBurnArc.MaximumSamples` (2,048). A **fast probe keeps
  `MaximumSamples`**: it is a search input, and trimming its brake would change
  the search rather than just make a build cheap. Every measured certified
  brake is 6–29 h, so the automatic 4 s step also clamped at 2,048; the explicit
  512 is the measured step. `FiniteBurnArc.MaximumSamples` itself and the hybrid
  capture's injection burn are unchanged.
* **A stalled coarse solve retries once at the reported resolution.**
  `TrySolvePinnedDepartureWithFallback` runs the 128-sample solve and, when it
  refuses, the 512-sample one. The tolerance is identical at both; the retry is
  there because a runtime's last-bit libm difference can leave the coarse
  iteration a fraction above the tolerance. Measured at Uranus 35 d and 1 g, the
  Mono build refused at 1.274 × 10⁻⁵ m/s while the .NET build converged, so
  without the retry that fixed-duration anchor would have moved from a plan to a
  refusal. Fast probes get no retry: their cheap decision is the search's, and
  the certified build after it is the authority.

Measured at the epoch (2026-11-15), Gateway departure, conic capture, in the
throwaway Release .NET harness. Builds are medians of five after two warm-up
builds, so tiered JIT is not in the number; the absolute times are about half
the step-7 record, but the before/after pair is the change:

| Plan | Δv before → after | Build before → after | Worst seam |
|---|---|---|---|
| Mars 90 d, 0.3 g | 44.3564 km/s (both) | 0.16 → **0.05 s** | 0.009 m / 1.7 × 10⁻⁵ m/s |
| Mercury 8 d, 1 g | 557.0380 (both) | 0.28 → **0.09 s** | 9.9 m / 4.1 × 10⁻³ m/s |
| Uranus 400 d, 1 g | 182.3393 (both) | 0.18 → **0.06 s** | 0.07 m / 2.2 × 10⁻⁵ m/s |
| Mars 20 d, 0.3 g | 270.8500 (both) | 0.23 → **0.06 s** | 0.02 m / 3.5 × 10⁻⁵ m/s |
| Mars 10 d, 0.3 g | 607.8259 (both) | 0.26 → **0.08 s** | 2.2 m / 1.3 × 10⁻³ m/s |
| Uranus 35 d, 1 g | 1984.4479 (both) | 0.40 → **0.11 s** | 2.2 m / 3.7 × 10⁻⁴ m/s |

The six fixed-duration answers are **identical to four decimals**, and every
seam is metres and milli-metres per second: the worst of the six is Mercury's
9.9 m and 4.1 × 10⁻³ m/s, a hundredfold inside the 1 km / 1 m/s gate. The
departure-burn-to-coast seam on the Uranus 35-day plan is **2.0 × 10⁻⁴ m and
3.4 × 10⁻⁶ m/s**, which is the seam the coast re-solve exists to keep closed.

`Plan()` is the floor search, so its cost is the number of certified builds it
pays for. The probe path is the same one the search used before step 1 — only
the certified builds it pays for got cheaper — so every measured case fell:
Uranus 1 g **3.11 → 0.22 s**, Uranus 0.3 g **0.48 → 0.21 s**, Mars 0.3 g
**1.97 → 0.60 s**, Mercury 1 g **0.56 → 0.25 s**, and Jupiter 0.3 g
**0.59 → 0.22 s**.

The floors are the first duration the certified build closes at, so the cheaper
build can change one where the coarse solve stops stalling. Four are unchanged:
Mars 0.3 g **6.73715 d**, Mercury 1 g **3.21610 d**, Uranus 0.3 g
**40.71332 d**, and Jupiter 0.3 g **13.33520 d**. **Uranus 1 g moves from
34.16041 to 30.55886 d** (2,037 → 2,299.29 km/s): the certified build's
128-sample departure solve converges at durations where the 512-sample one
stalled about 1.1 × 10⁻⁵ m/s above the tolerance, so the cost shield that used
to buy a refusal no longer does. It is a re-measured floor, not an error. The
returned plan is certified — `IsFeasibleAt` holds, the worst seam is **6.7 m /
8.4 × 10⁻⁴ m/s**, and a cold rebuild at 30.55886 d closes at 0.4 m /
1.0 × 10⁻³ m/s — and the window follows: **30.56–91.68 d** at 1 g and
**40.71–122.14 d** at 0.3 g. A direct build at the new 1 g maximum (91.67658 d)
is accepted with seven arcs and 736.02 km/s. Every fixed-duration anchor is
unchanged. Step 3 re-measured the floors and windows as anchors, and the
first-plot plan's close-out records them as final; its last step measured the
bracket and dropped it
([the bracket was not needed](#step-4-the-bracket-was-not-needed-2026-11-20)).

## Step 2: the search's probes are cheap and the answer is certified (2026-11-20)

Step 1 made the **certified** build cheap. Step 2 makes the builds the floor
search spends its time on cheap as well, while keeping the answer certified. The
fast two-body probe is unchanged. A new **full-field probe** quality sits
between it and the certified build:

* its fixed burns integrate the **summed field** (`burnGravity` stays
  `_gravity`), so its closure decision is the one the reported build makes;
* the pinned departure solve integrates its trial burns at **64 samples**
  (`TripPlanner.ProbeDepartureSamples`) and has **no 512 fallback**. The fallback
  protects a certified fixed-duration anchor; a probe is a search decision.
* the brake keeps the certified **512** samples (`BrakeSamples`);
* it measures with `MeasureFast`: a fixed burn reports its commanded
  acceleration, a conic coasts, and a break is measured against its own central
  body. There are no per-sample catalogue `Prepare` calls, and delta-v and
  clearance are not tracked.

The probe keeps the certified fixed-point stops (a probe's decision is meant to
be the reported build's) and skips the three settle passes. The fast two-body
probe keeps its own loose stops, its 2,048-sample brake, and its 128-sample trial
burns. Both probe qualities are search inputs; neither is ever reported.

**The answer is always certified.** `PlanBurnCoastBurnMinimum` rebuilds every
candidate with the default build — solve at 128 with the 512 fallback, brake at
512, full `Measure` — and returns it only when the drive and the chain accept it.
The fast answer is certified first. If that certificate refuses, the search
continues **above** it with full-field probes, seeded at `candidate × 1.2` with
the refused candidate as the low end; the certified refusal is in the search's
`tried` map, so the low probe is `[cached]` and free. The near-floor 0.2% retry is
applied to the seeded bracket before the wide bisection, so a narrow hole costs
one probe instead of a full bisection. At most **three** certificates are spent;
after that the last refusal is reported with its reason, never a probe. No
tolerance and no seam gate moved.

Measured in the warm Release .NET harness (medians of three, epoch, Gateway,
conic capture). Only Mars reaches the continuation path in .NET, because Mono's
last-bit difference is what refuses Jupiter's fast high:

| Case | `Plan()` before → after | Floor | Search |
|---|---:|---:|---|
| Uranus, 0.3 g | 0.213 → **0.230 s** | 40.71332 d (both) | certificate accepted |
| Uranus, 1 g | 0.222 → **0.239 s** | 30.55886 d (both) | certificate accepted |
| Mars, 0.3 g | 0.612 → **0.778 s** | 6.73715 d (both) | 5 probes, 2 certificates |
| Mercury, 1 g | 0.246 → **0.267 s** | 3.21610 d (both) | certificate accepted |
| Jupiter, 0.3 g | 0.224 → **0.240 s** | 13.33520 d (both) | certificate accepted |

The editor is the target, and its first `Plot()` (planner plus window, warm test
project) is where the continuation changes the cost:

| Case | Editor before → after | Floor before → after |
|---|---:|---|
| Uranus, 0.3 g | 1.806 → **1.713 s** | 33.60438 d (both) |
| Uranus, 1 g | 1.230 → **1.232 s** | 31.25256 d (both) |
| Mars, 0.3 g | 4.009 → **4.558 s** | 6.73715 d (both) |
| Mercury, 1 g | 2.288 → **2.356 s** | 3.21610 d (both) |
| Jupiter, 0.3 g | **14.555 → 9.552 s** | **13.27662 → 13.34149 d** |

Jupiter is the multi-million-kilometre case that used to freeze the nav
computer: its fast high is refused by the certificate in Mono, the old search
bisected the near-floor scatter with about fourteen certified builds, and the
new search does the same bracket with full-field probes. Mars is the one
regression, 4.01 → 4.56 s: its certificate refusal costs a second certificate
plus the five-probe continuation, and the step-2 bisection is still 0.05%.
Step 3's coarse growth and 1% bisection is the lever that removes that cost; the
full-field probe is the prerequisite this step added. Uranus and Mercury keep
their single certificate and are unchanged within noise.

The Jupiter floor moved **13.27662 → 13.34149 d** in the editor (+0.49%) because
the probe search certifies a different duration from the scatter; the window
follows, 13.341–40.024 d. It is a re-measured, certified floor, not an error: the
plan is rebuilt full-field, every arc has its measured clearance and delta-v, and
every seam is inside the 1 km / 1 m/s gate. The .NET Jupiter floor is unchanged
at 13.33520 d, so the runtime divergence the plan already records is still there;
Mars (6.73715 d), Mercury (3.21610 d), and Uranus (33.60438 / 31.25256 at that
step; the 1 g floor is re-measured on the merged tree) did not
move. The six fixed-duration Δv anchors are unchanged to four decimals.

The hybrid capture is threaded through the probe too: a probe's injection burn
stays a full-field burn (`fast && !probe` selects the two-body field), while its
measurement is the cheap one. `BuildProbeAtDuration` is a diagnostic the tests
use to show a probe's infinite clearance and zero coast delta-v; `Plan` never
returns it.

## Step 3: why the editor's Jupiter was slow (2026-11-20)

The user asked why Jupiter was still slow. At step 2 its first `Plot()` was
**9.55 s** in the editor against **0.24 s** .NET — a 40× ratio where Mars and
Uranus were ~5.5× — so the editor was not merely doing the same work slower. It
was doing a **different search**.

The trace below is a throwaway timing test on the warm Unity test project (epoch,
Gateway departure, conic capture, 0.3 g) against the Release .NET harness's
`probe plan jupiter 0.3 1`:

| | .NET | Editor |
|---|---|---|
| fast probes | 17 | **18** |
| fast high | **13.33520 d**, certifies at 12 passes | **13.07211 d** |
| certificate at the fast high | accepted | **refused**: *the brake does not close on the capture entry* (28,069.5 m, 1.0 m/s) |
| full-field probes (continuation) | 0 | **14 (+1 cached)** |
| second certificate | — | 13.34149 d, accepted |
| builds in `Plan()` | 18 | **34** |
| `Plan()` | 0.24 s | **9.55 s** |

The 9.55 s is the step-2 measurement; the traced run itself was 10.13 s on the
same code, which is the run the per-build timings below come from.

The editor's own per-build timings make the split unambiguous: the fast search
is **0.48 s** (18 probes at 20–40 ms), the refused twelve-pass certificate is
**1.07 s**, the fourteen full-field probes are **~5.7 s** (0.4–0.7 s each), the
second certificate is ~0.4 s, and the window build is 0.36 s. **The
continuation is the cost**, and it runs because Mono's fast probe accepts
13.07211 d where .NET's refuses it. That is the step-2 runtime divergence, seen
from the other side.

### The refusal is the brake pin's pass cap

The fast high is **not** a departure-solve stall and **not** a peak over the
drive:

* The certified build's **128-sample departure solve converges** at 13.07211 d;
  the 512-sample fallback never runs.
* The plan's peak is **4.6 m/s²** at the certificate, far inside the 9.81 m/s²
  drive; the drive is not the issue.
* The outer brake/departure fixed point runs its **twelve-pass
  `DefaultOuterPasses` cap** with the mismatch still falling about 3× a pass:
  7.29 × 10³ → 39.3 → 12.7 → 4.09 → 1.32 → 0.425 → **0.137 m/s at pass 11**.
  That residual, integrated over the ~356,000 s brake, is the **28 km** the
  chain gate reports. The pin needs about six more passes to reach metres.

The same duration with the cap doubled **certifies**: seven arcs, 2,270.99 km/s,
peak 9.700 m/s² (98.9% of the drive), worst seam **93.35 m / 8.0 × 10⁻³ m/s**
(.NET). A duration nudge is not the fix: direct certified builds at +0.2%
(13.09826 d), +0.5% (13.13747 d), and 13.2 d still miss the chain by 2,421 m,
1,959 m, and 1,520 m at twelve passes, so neither of the fast search's 0.2%
rungs would certify. Near the floor the chain is limited by the pin's
unconverged state, not by the trip time.

### The fix: one solver retry inside the certified build

`Build`'s **certified** burn–coast–burn path retries the build **once** at
`RetryOuterPasses = 24` when the plan refuses at the chain gate after its pin ran
the twelve-pass cap without converging (`BuildResult.PinStalled`). It is a
solver retry, not a relaxed answer: no tolerance, no gate, no search rule, and
no probe changes. A build that converges never pays it, and a probe never
retries. The trace line is `pin retry at … d: 12 -> 24 passes, after …`.

Warm Release .NET harness, `Plan()` (medians of three):

| Case | `Plan()` before → after | Floor before → after | Search |
|---|---:|---:|---|
| Uranus, 0.3 g | 0.230 → **0.226 s** | 40.71332 d (both) | certificate accepted |
| Uranus, 1 g | 0.239 → **0.233 s** | 30.55886 d (both) | certificate accepted |
| Mars, 0.3 g | 0.778 → **0.464 s** | 6.73715 → **6.73042 d** | refusal → pin retry → certificate |
| Mercury, 1 g | 0.267 → **0.261 s** | 3.21610 d (both) | certificate accepted |
| Jupiter, 0.3 g | 0.240 → **0.231 s** | 13.33520 d (both) | certificate accepted |

Editor first `Plot()` in the warm test project (planner plus window; two runs
per case, the first shown):

| Case | Before → after | Floor after | Window after |
|---|---:|---:|---|
| Uranus, 0.3 g | 1.713 → **1.87 s** | 33.60438 d | 33.604–100.813 d |
| Uranus, 1 g | 1.232 → **1.25 s** | 31.25256 d | 31.253–93.758 d |
| Mars, 0.3 g | 4.558 → **3.25 s** | **6.73042 d** | 6.730–20.191 d |
| Mercury, 1 g | 2.356 → **2.42 s** | 3.21610 d | 3.216–9.648 d |
| Jupiter, 0.3 g | **9.552 → 3.07 s** | **13.07211 d** | 13.072–39.216 d |

Uranus and Mercury take the identical path to step 2, so their small differences
are run-to-run spread (a second run gave 1.75, 1.29, and 2.44 s). Jupiter is
**3.1× faster** and Mars **1.4×**, and every case is now under ~3.3 s in the
editor. The editor's Jupiter floor moves **13.34149 → 13.07211 d** because the
retry certifies the fast search's own high — the same duration .NET would refuse
without the retry, and the reason the two runtimes still disagree on which
scatter point is the floor. The .NET Jupiter floor stays 13.33520 d; the .NET
Mars floor moves to **6.73042 d**, the same re-measured duration as the editor's.
Both new floors are certified plans with every arc's clearance and delta-v
measured, and their seams are inside the 1 km / 1 m/s gate (the Jupiter 13.07211
plan: 93.35 m / 8.0 × 10⁻³ m/s in .NET; the flight suite asserts the editor's
floor plans through the same gate).

The six fixed-duration Δv anchors **do not move with the retry or the cheaper
build** — on the merged tree they are Mars 90 d 44.3543 km/s, Mercury 8 d
557.0380, Uranus 400 d 182.3124, Mars 20 d 270.8500, Mars 10 d 607.8259, and
Uranus 35 d 1984.4479, the approach-leg values to four decimals — because every
one of them converges
well before the twelve-pass cap. The window's right end is still a feasible
build at 3 × the floor (39.216 d at Jupiter, 20.191 d at Mars): the retry
changes the floor, not the window rule, and `FlightSession` reuses the stored
floor plan for a request at the floor's own duration.

## Step 4: the bracket was not needed (2026-11-20)

The plan's last step was to replace the 15% walk-down and 0.05% bisection with
coarse growth and a 1% bisection, so that ~7 probes replace ~14. Its premise was
the step-2 trace, where the editor's Jupiter certificate refused and **14
full-field continuation probes** dominated `Plan()`. Step 3 removed that
continuation — the certified build retries a stalled pin and the same duration
then certifies — so the probe count a coarser bracket would remove no longer
exists. The step is **measured and dropped**, not implemented: the search and
its bracket are unchanged.

The evidence is the .NET harness's trace, identical in all five cases:
`fast`, `probe 0`, `full 0`, `cert 1`. One certified build, **zero full-field
probes**, one certificate. Mars is the one exception, and it is inside its
certified build: a `pin retry` (12 → 24 passes) and still one certificate. No
measured case reaches the continuation, so nothing is left for a bracket to
save.

**Historical, pre-crossing.** The table below is the editor's first `Plot()` as
it stood **before the trip-time window solved the zero-coast crossing**. It is
kept as history and its 1.28–3.03 s must not be quoted as the current cost; the
current numbers are in [the route benchmark](#the-route-benchmark-2026-11-24).
The floors and windows in it are also pre-[ADR-019](/decisions/adr-019-station-calls-and-departure.md)
and have been re-baselined.

Final editor first `Plot()` on the warm test project (epoch 2026-11-15, Gateway,
conic capture), the same measurement the plan opened with:

| Case | Original | Final | Floor | Window |
|---|---:|---:|---:|---|
| Uranus 0.3 g (default) | 27.3 s | **1.80 s** | 33.60438 d | 33.60–100.81 d |
| Uranus 1 g | 2.57 s | **1.28 s** | 33.65372 d | 33.65–100.96 d |
| Mars 0.3 g | 13.5 s | **2.99 s** | 6.73042 d | 6.73–20.19 d |
| Mercury 1 g | 4.17 s | **2.29 s** | 3.21610 d | 3.22–9.65 d |
| Jupiter 0.3 g | 33.6 s | **3.03 s** | 13.07211 d | 13.07–39.22 d |

The goal was a certified first plot in roughly 3 s in the editor at both levels,
and the merged tree met it **before the crossing**: the five cases were 1.28–3.03 s
(a second run gave 1.98, 1.30, 3.02, 2.29, and 3.05 s). .NET's `Plan()` on the
same tree is 0.21–0.38 s, so the editor's remaining gap is per-build cost, not
search shape.

**Since step 3 of the burn-only plan the preview window also solves the
moving-target minimum** (`PlanFastest`: the coast floor plus the zero-coast
crossing), so the same five first plots are **2.81, 3.08, 5.07, 3.89, and 4.61 s**
in that order — the added 1–2 s is the crossing, not a longer floor search. Those
are still pre-ADR-019 Editor numbers; the current six-route measurement is in
[the route benchmark](#the-route-benchmark-2026-11-24). The floors and the .NET
`Plan()` costs above are unchanged; Uranus does not win the zero-coast branch but
pays for the attempt.

### What the remaining time is

Mars and Jupiter are ~3.0 s because they are now **one certified build plus
the window build**, paid at the editor's per-build price; the search in front of
them is fast probes that cost milliseconds. Mars alone pays a **pin retry**, and
that makes its certified build cost about twice a converged one: the first
twelve outer passes are repeated by the twenty-four-pass retry, roughly **0.4 s**
of its 3.0 s.

That duplicated work is the last known lever. **Resuming the brake/departure pin
in place from its twelfth-pass state, instead of rebuilding the burn at
twenty-four passes, would remove the twelve repeated passes.** It is an
unmeasured opportunity, not work in this plan: the retry runs only when the pin
stalled, and it is what certifies the current floors (Mars 6.73715 → 6.73042 d,
Jupiter 13.34149 → 13.07211 d) without moving a tolerance or a gate.

### The runtime divergence is a property, not a bug

The .NET harness and the editor disagree on which near-floor point is the floor
at the giant planets: Uranus 0.3 g **40.71 d .NET against 33.60 d in the
editor**, Uranus 1 g 30.56 against 33.65, and Jupiter **13.335 against 13.072**.
Both numbers are **certified full-field plans**: each is rebuilt with the summed
field, every arc carries its measured clearance and delta-v, and every seam is
inside the 1 km / 1 m/s gate. The near-floor basin is a scatter rather than a
boundary — a duration's feasibility is decided by whether the departure Newton
stalls and by how many passes the brake pin needs — so a last-bit libm difference
between Mono and .NET selects a different needle.

That is a characteristic of the basin, not a defect to reconcile. **The editor's
number is the one that ships**, which is why the anchors in
[testing](/technical/testing.md) and the profile docs are its numbers; the .NET
figures stay as the harness's own measurement and as evidence that both points
are certified. Whatever the runtime, a reported floor is a certified full-field
plan, never a probe's answer.

The same basin selects a different Uranus floor on Unity 7's CoreCLR Editor and
on the plain .NET 10 harness; the side-by-side runtimes are in
[the Unity 7 experiment](/technical/unity-7-coreclr.md).
## Post-close re-measure (step 4b merged, 2026-11-20)

The **planetocentric approach leg** landed after the first-plot plan and was
merged on top of it. It changes the arrival the near-floor basin first closes
at, and the first-plot work changes which certified duration the search reaches,
so the floors were re-measured on the merged tree. Measured at the epoch from
Gateway with the conic capture, medians in the warm Release .NET harness and
first `Plot()` in the editor's warm test project:

| Case | .NET `Plan()` | Editor first plot | Editor floor | Editor window |
|---|---:|---:|---:|---:|
| Uranus, 0.3 g | **0.208 s** | **1.80–1.98 s** | **33.60438 d** | 33.60–100.81 d |
| Uranus, 1 g | **0.213 s** | **1.28–1.30 s** | **33.65372 d** | 33.65–100.96 d |
| Mars, 0.3 g | **0.384 s** | **2.99–3.02 s** | **6.73042 d** | 6.73–20.19 d |
| Mercury, 1 g | **0.241 s** | **2.29 s** | **3.21610 d** | 3.22–9.65 d |
| Jupiter, 0.3 g | **0.214 s** | **3.03–3.05 s** | **13.07211 d** | 13.07–39.22 d |

The .NET floors are **30.55886 d** (Uranus 1 g), **40.71332 d** (Uranus 0.3 g),
**6.73042 d** (Mars 0.3 g), **3.21610 d** (Mercury 1 g), and **13.33520 d**
(Jupiter 0.3 g), all seven-arc trips with no approach: their brakes start outside
the ceiling. The editor's 1 g floor is the one floor plan whose brake starts
inside it, so it carries the approach arc and eight arcs. The near-floor basin
is still needle-shaped; the returned duration is a certified plan, not a smooth
boundary, so the background retime keeps reusing the window's stored floor plan.

Direct builds at both Uranus maxima are accepted: eight arcs, **668.12 km/s** at
1 g and **674.01** at 0.3 g, so the slider's right end is feasible. The
fixed-duration plans are re-measured against the approach-leg values, not the
pre-approach ones: **Uranus 400 d at 1 g is 182.3124 km/s** (break 4.048,
departure burn 90.17, brake 81.39, capture 0.001 + 0.010, with a 7.544-day
approach from the 52,795,223.9 km ceiling to 368,111.4 km), **Mars 90 d is
44.3543** (a 6.032-hour approach from 588,785.9 km to 92,922.5 km), Mercury 8 d
is 557.0380, Mars 20 d 270.8500, Mars 10 d 607.8259, and Uranus 35 d 1984.4479.
Every one is identical to four decimals to main's approach-leg value, so the
cheap build moved no fixed-duration answer.

The merged approach leaves Mercury and Mars alone and moves a Uranus floor only
where the brake starts inside the ceiling. The **flight suite** on the merged
tree (`tools/check.sh --tests flight`) passes; the exact run is reported in the
merge's log entry. The tables above are the current anchors; the earlier
sections record how each measurement was reached.

## Where one build's time goes (2026-11-24)

The route-cost plan assumed the outer pin's passes and the 512-sample arcs were
where a build spends its time. This step measured it instead, for the two calls
the player waits on, so that the next step aims at the phase that actually
dominates.

**Machine and runtime.** Apple **M4 Max** (Mac16,5, 64 GB), macOS 27.2.1, Unity
**6000.3.28f1** editor in batch mode (`-nographics`), **Mono**, in the warm
EditMode test project. These are **editor/Mono numbers**, not the Release .NET
harness's, and they do not transfer as absolute times. Two sessions were run;
the one below is the second (warm test project, no suite around it). The first
was **441 ms** and **3.82 s**, about 7% slower in both cases.

**Warm-up rule.** Each case is called once untimed to JIT the path and warm the
field, then three measured runs; the table's wall, allocation, and phases are
the median run. The planner and its `GravityField` are shared by the warm-up and
the runs, so one-time field setup is not charged to a build. One further run per
case with `TripPlanner.Metrics = null` checks the instrumentation itself: **413.7
ms** against 412.5 and **3.560 s** against 3.563, inside the run-to-run spread.

**Allocations.** Mono returns **0** from
`GC.GetAllocatedBytesForCurrentThread` in this editor, so the allocation column
is Unity's **GC Allocated In Frame** profiler counter, read before and after the
synchronous call. No planner worker runs during the measurement, so the delta is
the call's own managed allocation; it includes the returned plan, which the
planner keeps.

**Cases.** Epoch JD 2461359.5, Gateway departure, Mars at 0.3 g, conic capture.
A **retime** is one `PlanAtDuration` at **33.70 d**, mid-window. A **first plot**
is `PlanFastest`: the coast floor plus the burn-only moving target. It does not
include the window's six duration probes, which `FlightSession.WindowFor` adds
on the real plot.

| | Retime, 33.70 d | First plot (`PlanFastest`) |
|---|---:|---:|
| Wall, median of three | **412 ms** | **3.56 s** |
| Allocated (`GC Allocated In Frame`) | **615 KiB** | **31.8 MiB** |
| Certified builds / fast probes / full-field probes | 1 / 0 / 0 | 1 / 21 / 0 |
| Burn-only builds | — | 3 |
| Outer pin passes | **10** | **174** (162 fast, 12 certified) |
| Pin retries | 0 | 0 |
| **Pin loop** | **294 ms, 71.3%** | **1.79 s, 50.3%** |
| — brake integration | 82 ms, 19.9% | 280 ms, 7.8% |
| — pinned departure solve | 165 ms, 39.9% | 739 ms, 20.7% |
| Settle loop | 7 ms, 1.7% | 7 ms, 0.2% |
| Burn-only seam solve | — | 1.04 s, 29.1% |
| **Reported 512-sample arcs** | **2, 1,024 samples** | **8, 4,096 samples** |
| — integrate and tabulate | 17 ms, 4.1% | 69 ms, 1.9% |
| — measure | 17 ms, 4.0% | 68 ms, 1.9% |
| Probe finite-burn arcs | — | 26, 28,288 samples, 0.4% |
| Untimed remainder | 78 ms, 18.8% | ~16% |

The retime is **one certified build with ten outer passes**. The **pin loop is
71% of the wall time**; inside a pass the departure solve takes about 16.5 ms and
the brake about 8.2 ms, and the other ~20 ms is the climb, the approach, and the
seam arithmetic. The two reported arcs that the plan keeps are only **8%** of
the build: integrating and tabulating them is 4.1%, measuring them another 4.0%.
Their two interpolation tables are about 49 KB of the 615 KiB the build
allocates; the rest is the build's own churn. **Warm-starting the pin is
therefore the retime's lever**, and trimming the reported arcs is not.

The first plot is now dominated by its **search**, not its answer: 162 of the
174 outer passes belong to 21 fast probes, and the floor certificate is the
other 12. The coast floor is **61.7%** of the plot and the burn-only crossing
**38.3%**; within those, the pin loop is **50.3%**, the burn-only seam solve
**29.1%**, and all reported arcs, probe arcs included, are under **5%**. The
eight reported arcs are 512 samples each because the certificate and the three
burn-only moving-target passes each build a departure burn and a brake.

The counts are exact; the time split is `Stopwatch` timestamps at phase
boundaries and carries the run-to-run spread above. Work that is not bracketed —
the coast skeleton, the Lambert solve, the capture chain, the conic arcs'
measurement, and the plan's construction — is the remainder. The pin loop's early
refusals add their elapsed time before returning; the settle loop's do not,
though neither occurs in these two cases.

**The plan values did not move.** The retime reports 33.70000 d. The first plot's
coast floor is the live anchor at **16.84485 d**; the plan it returns is the
shorter burn-only crossing at **16.48669 d**, the nav minimum. Both are after
[ADR-019](/decisions/adr-019-station-calls-and-departure.md)'s short escape
break and ballistic climb re-baselined the pre-departure values (Mars 0.3 g
**6.73042 d**, Mars 90 d **44.3543 km/s**) to **16.84485 d** and **38.9678
km/s**. The flight suite enforces the new ones; this step changed no tolerance,
gate, pass cap, or returned plan.

The diagnostic is `TripPlanner.Metrics` and `PlanMetrics`; the measurement is
`RouteBuildMetricsTests`, which prints this split and asserts only structure and
the Mars floor, never a time.

## The route benchmark (2026-11-24)

The route-cost plan's steps 3 and 4 change how a plot, a retime, and Begin are
built, so they need a repeatable instrument that can tell a real change from the
editor's own spread. `tools/bench.sh` is that instrument. It is **not part of
`tools/check.sh`**: it is an editor `-executeMethod` entry point
(`PlanningBenchmark.Run`), and the default check runs `-runTests` only, so a
default check cannot start it. Step 2 also confirmed the default path writes no
benchmark output.

**Command.**

```bash
tools/bench.sh              # run and compare against the committed baseline
tools/bench.sh --record     # run, show the deltas, then replace the baseline
```

**Machine and runtime.** Apple **M4 Max** (16 cores, 64 GB), macOS 27.2.1, Unity
**6000.3.28f1** editor in batch mode (`-nographics`), **Mono**, in the warm test
project. These are editor/Mono numbers. The player's is a Play Mode number with
the editor attached; this step did **not** measure the Play Mode figure, so it
claims no ratio. The player's ~4 s first plot is close to the Earth→Mars plot
below (4.1 s), but the headless Begin there is **9.0 s**, not ~4 s, so the two
numbers are not the same measurement yet.

**Warm-up rule.** One untimed call per case, then three measured runs; the
reported number is the **median of three**. The planner, its `GravityField`, and
the session live across all six routes, so one-time field setup is not charged to
a measured call. Two repeat runs against a baseline recorded in the same session
moved every measured phase by **at most 2.5%**, and most by under 1%: that is
the instrument's noise floor here. A change smaller than a few percent needs
several runs to see. The suite records times only; step 1's split above already
carries the allocation for both calls.

**Cases.** Epoch JD 2461359.5, conic capture. The Earth departures start on the
**Gateway** station, the anchor every earlier measurement uses. The reverses
start in the planet's **conic parking orbit**, with the orbit's phase prograde
relative to the planet's own flight. All routes use the **0.3 g** default except
Venus→Earth and Uranus→Earth at **1 g**: 0.3 g cannot lift out of those wells.
The phases are:

* **Plot** — `PlanFastest` followed by the cold window build
  (`FlightSession.MaximumPreviewSeconds`), the exact pair `WindowFor` runs. It
  bypasses the session's window cache, so it is the player's first plot, not a
  repeat selection.
* **Retime mid / max** — one `PlanAtDuration` at the window's middle and at its
  maximum (the slider's right end).
* **Begin** — plot on the session at the epoch, advance the clock **three
  hours**, then call `FlightSession.Begin` itself. Until
  [step 5](#step-5-begin-flies-the-fresh-preview-2026-11-25) that was
  `PlanFastest` at the moved date followed by `PlanAtDuration` at the window
  maximum; since step 5 it is the reuse decision plus whatever it forces. The
  plot that sets the preview up is untimed: the plot phase already measured it,
  and the session's window cache makes the repeat free.
* **Begin @max** — the same, after a retime of the preview to the window's
  right end, which is the player's longer trip.

All six routes, median milliseconds with the repeat run's delta in each cell and
the sum of the measured phases in the last column:

| Route | Level | Plot | Retime mid | Retime max | Begin | Begin @max | Begin total | Total |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Earth → Mars | 0.3 g | **4,121** (+2.5%) | 468 (+2.1%) | 377 (+2.3%) | **9,024** (+1.2%) | 347 (+1.7%) | **9,370** (+1.2%) | +1.5% |
| Earth → Venus | 0.3 g | **9,663** (+0.7%) | 475 (+1.0%) | 466 (+0.9%) | 4,326 (+0.5%) | 481 (+1.0%) | 4,807 (+0.4%) | +0.6% |
| Earth → Uranus | 0.3 g | **2,046** (+0.4%) | 494 (+0.8%) | 482 (+1.2%) | 1,656 (+0.6%) | 489 (−0.1%) | 2,145 (+0.4%) | +0.5% |
| Mars → Earth | 0.3 g | 396 (+0.5%) | — | — | — | — | — | +0.5% |
| Venus → Earth | 1.0 g | 413 (+0.5%) | — | — | — | — | — | +0.5% |
| Uranus → Earth | 1.0 g | 492 (−0.2%) | — | — | — | — | — | −0.2% |

**The three reverses cannot plot at this epoch**, so their retime and Begin
phases are not measured; a refused plot has no window to slide. The refusals are
recorded, not tuned away:

* **Mars → Earth** refuses in the coast floor search. Its duration seed is
  **4.36 d** (it scales with the square root of the planet-to-planet distance),
  the search grows in twelve 20% steps to **38.84 d**, and every probe's short
  arc is retrograde (`transfer angle 21.0°`). A fixed **90 d** build is
  **feasible** (90.00000 d), so the trip exists and the floor search's growth cap
  cannot reach it. This is a planner gap, not a benchmark input.
* **Venus → Earth** refuses the same way at a **1.0°** short arc, and a fixed
  90 d build is refused too (*the approach conic cannot reach the handover
  ceiling from the brake's start*). No root cause is established.
* **Uranus → Earth** refuses with *no room for the break and the escape climb* at
  every probe up to **143.6 d**, and at 90 d. A departure from Uranus's parking
  orbit must climb through the giant's very large sphere before the departure
  burn, which does not fit a trip of that length.

The Earth plots show the cost the player pays. **Earth → Venus is the slowest at
9.7 s**, and **Begin at Earth → Mars was 2.2× its plot (9.0 s against 4.1 s)**:
the coast floor's certificate refused once at the moved date and the full-field
continuation was paid, where the epoch's plot certifies first time. That second
wait is gone: [step 5](#step-5-begin-flies-the-fresh-preview-2026-11-25) made
Begin fly the drawn plan inside the preview's freshness window. The retimes
are 0.37–0.49 s at every measured point, so a slider drag is an order of
magnitude cheaper than a plot.

**The plans did not move.** Earth → Mars still plots the nav minimum at
**16.48669 d** over the **16.84485 d** coast floor; Earth → Venus is 14.10909 d,
Earth → Uranus 92.13088 d, and the window maxima are 49.46, 42.33, and 276.39 d.
No tolerance, gate, pass cap, seed, or returned plan changed. The one production
edit is visibility: `FlightSession.MaximumPreviewSeconds` is `internal` and the
Simulation assembly grants `InternalsVisibleTo("TimeToExplore.Editor")`, so the
benchmark times the real probe loop instead of a copy that can drift.

The baseline is `tools/planning-benchmark-baseline.json`: machine, Unity version,
date, and the per-route per-phase milliseconds. A run whose machine or Unity
version differs says so and states that its deltas compare the machines, not the
code. The report stays quiet below a **25%** rise and lists every phase at or
above it. The threshold is not a gate in `tools/check.sh`.

`PlanningBenchmarkTests` (the `core` category) covers the parts that must not
drift: every route resolves its bodies and departs from the right place, the
baseline round-trips and refuses a malformed one, a baseline from another machine
or Unity version is called not comparable, the delta is a percentage, only a 25%
rise is a regression, and the table shows each phase's milliseconds and delta,
plus the summed total. It never asserts a time.


## Step 3: warm-starting the pin (2026-11-24)

The pin is the brake/departure fixed point: the brake's duration and thrust
direction, the departure burn's duration and direction. Every build started it
from a **kinematic estimate** — a brake one second long aimed retrograde, and a
departure burn the reference coast's own speed change implies — and walked in
from there. Step 1 measured that walk as **71% of a retime** and **half of a
first plot**, with **162 of the plot's 174 passes** inside the floor search's
fast probes. A neighbouring solved trip already knows the answer, so step 3
starts the pin from it.

`PinSeed` is a value type carrying those four numbers and the duration they
converged at. It deliberately **does not carry the escape ray**: the climb is
derived from the time budget on every pass, and the ray is what decides which
basin the pin settles in. A build that closed its chain returns the pin it
settled on (`BuildResult.Seed`, and `TrajectoryPlan.PinSeed`), so one build can
hand it to the next; a refusal or a stretched plan carries none. `Build(...)`,
both burn–coast–burn builders, and `PlanAtDuration` take an optional seed, and a
seeded pass 0 also **flies the planetocentric approach** when the seeded brake is
long enough to reach the ceiling, instead of dropping it as a cold pass 0 must.

### The guards

A seeded attempt is a **solver budget**, not a relaxed answer. It runs a few
passes — **6** for a certified build (`SeedOuterPasses`) and **2** for a probe
(`ProbeSeedOuterPasses`) — and if it has not produced the answer by then the
build is repeated cold at the normal cap, with the certified path's own
12 → 24-pass retry. The tolerances, the chain gate, and the cold caps do not
move. A certified attempt is accepted when it **closed its chain**: a cold build
whose pin plateaus above its own tolerance is accepted on exactly those terms. A
**probe** is accepted only when its pin **settled**, because a probe's verdict is
what the floor search decides on.

The guards that were needed, and why:

* **The floor search's fast probes are not seeded.** A seed lets a stalled fast
  probe close, and that moves the floor's frontier: measured at Uranus, the fast
  search walked its high from **92.13088 d to 91.07860 d**, the certificate
  refused there, and the continuation found nothing, so `Plan()` returned a
  refusal. **The floors are a hard gate**, so only the **full-field
  continuation** is seeded; it runs above a refused certificate and its probes
  are the expensive ones (64-sample solve, 512-sample field brake). With that
  scope the three measured floors are identical before and after, on the same
  tree either side of the change: Mars **16.84485 d**, Venus **14.31827 d**,
  Uranus **92.13088 d**.
* **No seed from a refusal, a stretch, or across the family boundary.** Only a
  plan that closed its chain carries one. The flight session does not seed the
  **two lowest slider steps** (`SeedExcludedLowFraction`, 2/63, pinned against
  the HUD's 64-step control), because the window's minimum is where the
  burn-only crossing and the short coast meet the coast profile.
* **A seed only starts a nearby trip.** `PinSeed.MaxRelativeGap` is 20% of the
  duration it converged at — the floor search's growth step — and a miss is the
  cold start.

### Where it is used

* `TripPlanner.SearchFloor`'s `Probe(seconds)` closure keeps the last feasible
  probe's seed and hands it to the next **continuation** probe.
* `FlightSession` stores the seed with each `CachedRetime` and with the window's
  floor plan (`PreviewWindow.FloorSeed`). A retime build starts from the
  **nearest** cached entry's seed, else the floor plan's, else cold. The nearest
  entry is the cache's own job; the session does not add matching logic.

### The measurements

Beats at JD 2461359.5 from Gateway, conic capture, 0.3 g, in the warm EditMode
project (editor/Mono). Cold and seeded are the **same duration**, one slider
step apart — a neighbouring cache entry, which is the player's drag.

| Planet | Duration | Cold passes / wall | Seeded passes / wall | Delta-v cold / seeded | Worst arc end |
|---|---:|---|---|---|---|
| Mars | 27.47782 d | 12 / 491 ms | **6 / 330 ms** | 245.7294 / 245.7294 km/s | 1.3 m / 1.9 × 10⁻⁴ m/s |
| Venus | 23.51515 d | 12 / 471 ms | **6 / 340 ms** | 123.2405 / 123.2405 km/s | 0.13 m / 7.2 × 10⁻⁶ m/s |
| Uranus | 153.55147 d | 9 / 482 ms | **6 / 376 ms** | 461.8193 / 461.8193 km/s | 1.2 m / 1.5 × 10⁻⁵ m/s |
| **Total** | | **33 / 1,444 ms** | **18 / 1,046 ms** | | |

That is **45.5% fewer pin passes** for the same three durations, and **28% less
wall time** (1,444 → 1,046 ms; 33%, 28% and 22% per planet). The plans are the
same trip: delta-v equal to four decimals, the same arcs, and every arc end
inside the 1 km / 1 m/s gate. The session's own path measures the same:
`SetPreviewDuration` at one step past a cached plan takes **6** passes against a
cold build's **12**.

The equality sweep covers more than one step. Six slider positions — the
minimum, steps 1, 2, 7, 31 and the maximum — at Mars, Venus and Uranus, cold
against seeded, give identical delta-v at every one. The worst arc-end
difference in the sweep is **120.0 m / 1.3 × 10⁻² m/s** (Mars step 7); Uranus
stays under **5.8 m / 5 × 10⁻⁵ m/s**. A deliberately wrong seed (a brake that
would start before the departure, a burn from no trip) is abandoned after a few
passes and returns the cold plan exactly, with the extra cost of those passes.

**The plot does not win.** Below the floor every fast probe refuses, so there is
nothing to seed from until the first feasible probe — which is the floor itself.
From there, every probe that could be seeded is one whose verdict decides the
floor, and accepting a seed-changed verdict moves it. The continuation is seeded
and settles rarely, so the plot moves only by noise: `RouteBuildMetricsTests`
reports the same **174 pin passes (162 fast, 12 certified)** as step 1 before
the change, and the benchmark's three plots are inside the repeat spread. The
saving this step banks is the retime, where the pin is **71%** of the wall time
and one slider step is enough.

### Benchmark

`tools/bench.sh`, before (2026-11-24) and after (2026-11-25), median of three,
same machine and Unity version. Milliseconds; the delta is after against before.

| Route | Plot | Retime mid | Retime max | Begin | Begin total |
|---|---|---|---|---|---|
| Earth → Mars | 3,913 → **3,861** (−1.3%) | 448 → **441** (−1.6%) | 356 → **352** (−1.1%) | 8,759 → **8,989** (+2.6%) | 9,097 → **9,317** (+2.4%) |
| Earth → Venus | 9,465 → **9,669** (+2.2%) | 468 → **457** (−2.4%) | 459 → **449** (−2.2%) | 4,270 → **4,187** (−1.9%) | 4,743 → **4,650** (−2.0%) |
| Earth → Uranus | 2,028 → **1,989** (−1.9%) | 486 → **477** (−1.9%) | 476 → **466** (−2.1%) | 1,646 → **1,607** (−2.4%) | 2,130 → **2,083** (−2.2%) |
| Mars → Earth | 393 → **383** (−2.5%) | — | — | — | — |
| Venus → Earth | 408 → **399** (−2.2%) | — | — | — | — |
| Uranus → Earth | 491 → **480** (−2.2%) | — | — | — | — |

Every phase is inside the instrument's **2.5%** repeat spread, and the after run
is also about 2–3% faster than the committed baseline on phases this step does
not touch (the three reverse plots). **No phase changed beyond noise.** The
benchmark's retimes sit at the window's middle and maximum — **33.0 d and
49.5 d** at Mars — which is outside the seed's 20% cover, so they are cold by
construction; the player's drag is **1.6%** per step and is the path the pass
counts measure. Reading the benchmark as evidence that the retime did not
improve would be a mistake; reading it as evidence that the plot did not improve
is correct.

## Step 4: prefetching the slider's neighbours (2026-11-25)

*(The measurements below belong to the original two-and-three-step policy. The
current policy opens the plot eight steps above the minimum and prefetches six
each side, with twelve ahead of a drag: see
[the start trip and the wider prefetch](#step-8-the-plots-start-trip-and-the-wider-prefetch-2026-11-27).)*

The cache made a step the player had already waited for free, and the warm start
made the next step's build cheaper, but a **new** step was still one build away.
This step fills the slots the player is about to ask for, on the same worker, so
a drag publishes from the cache instead of building.

**The policy.** A slider step is `(PreviewMaximumSeconds −
PreviewMinimumSeconds) / 63`, because the HUD offers **64** whole steps across
the window. After a preview publishes, the session queues **two steps each side**
of the published duration; a fresh plot starts at the window minimum, so its two
lower steps clamp away and nothing is built below the minimum. While the player
drags, each accepted ask queues **three steps in the direction of travel**. The
direction is inferred inside `FlightSession`: the sign of the new ask's step
index against the last accepted ask's, so `RequestPreviewDuration` keeps its
signature and the HUD passes nothing extra. The index is clamped to
`0…63`; a step outside the window is skipped, never faked.

**The priority rule.** Prefetch is the **lowest** priority on the one background
worker, which already builds retimes and previews:

* the worker takes a queued retime, then a preview, then **one** prefetch item,
  in that order, and re-checks the queues between items;
* a real request clears the queued prefetch at once — a retime, a rebuild, a
  plot, a synchronous retime, a discard, a style or burn-level change, and any
  departure-date change — so the queue never sits in front of the player's ask;
* a prefetch never publishes and never bumps `_retimeGeneration` or
  `_previewGeneration`. It can only write a cache slot. `IsRetimePending`,
  `PendingPreviewSeconds`, and the published preview are untouched by it.

**The latency tail is one build.** An in-flight build cannot be cancelled, so a
real request that arrives while a prefetch item is building waits for that item
and then its own build. The remainder of the prefetch is at most one build, and a
build's own cost varies with where it sits in the window: measured at Mars, the
neighbour one step above the floor (16.49–17.01 d) takes **942 ms** cold against
**442 ms** at 1.5× the minimum, while the prefetch's own builds in the drag
table's later steps are **343–405 ms**. That is the whole added tail; there is no
second queued prefetch behind it, because the worker takes one item at a time and
any ask clears the rest.

**The inputs are the preview's, frozen.** A prefetch builds from
`_previewDeparture` and from the burn level and arrival style **captured when the
preview was plotted**, not from the live values, and from the window captured at
that publish. A slot filled under different inputs is a slot no retime can read.
Each item also starts from the nearest cached plan's `PinSeed` (step 3's
`RetimeSeed`), so a prefetch costs the warm build; it never starts cold near a
neighbour. Only a **feasible** plan is cached: a step in the short-coast gap that
`PlanAtDuration` refuses leaves no slot, and a later ask builds and reports the
refusal exactly as before.

**The cache bound does not move.** Six extra entries at most (two after a plot,
three after a drag step) against the **64** slots per window, which already
evict the oldest entry. `MaxCachedRetimesPerWindow` stays 64.

### The drag benchmark

`tools/bench.sh` gained a **drag** phase: it plots on the real session, waits for
the plot's own prefetch to settle, then requests **eight consecutive steps from
the window minimum**, each after the previous publish, and times every request to
its publish. The phases are `drag-median` and `drag-worst`; the note records how
many steps were built, how many came from the cache, and how many the prefetch
filled. `TTE_BENCH_NO_PREFETCH=1` times the same drag with prefetch disabled.

The same route set, level, epoch and runtime as the other phases (M4 Max, macOS
27.2.1, Unity 6000.3.28f1 editor in batch mode, Mono, warm test project). Two
runs on 2026-11-25, milliseconds. "Prefetched" counts the neighbours built
*during the drag*; the plot has already queued two more before it starts.

| Route | Prefetch | Median | Worst | Built | From cache | Prefetched |
|---|---|---:|---:|---:|---:|---:|
| Earth → Mars | on | **362** | **376** | **0** | **8** | 6 |
| Earth → Mars | off | 386 | 1,113 | 8 | 0 | 0 |
| Earth → Venus | on | **359** | **405** | **1** | **7** | 5 |
| Earth → Venus | off | 387 | 1,064 | 8 | 0 | 0 |
| Earth → Uranus | on | **363** | **366** | **1** | **7** | 5 |
| Earth → Uranus | off | 372 | 496 | 8 | 0 | 0 |

The eight request-to-publish times show where the win is:

| Route | Prefetch | Steps 1–8 (ms) |
|---|---|---|
| Earth → Mars | on | 1, 0, 376, 372, 374, 362, 360, 360 |
| Earth → Mars | off | 952, 1,113, 388, 382, 386, 371, 365, 368 |
| Earth → Venus | on | 0, 0, 405, 376, 377, 359, 358, 343 |
| Earth → Venus | off | 775, 1,064, 410, 383, 387, 367, 367, 347 |
| Earth → Uranus | on | 0, 0, 366, 360, 362, 363, 363, 365 |
| Earth → Uranus | off | 496, 476, 374, 369, 371, 372, 370, 372 |

**What it buys, and what it does not.** The **first two steps after a plot** are
answered from the cache — 0–1 ms against 775–1,113 ms — and the **worst** step
falls by **62–66%** at Mars and Venus (1,113 → 376 ms and 1,064 → 405 ms) and
**26%** at Uranus (496 → 366 ms). The
expensive step is the one just above the floor, and it is the one the player is
most likely to take first, because the plot starts at the minimum. Every step the
prefetch has not reached still costs about one build: the **median** only moves
2–7%, because a build (≈0.36 s) is about as long as the handle takes to produce
the next step, so the request lands as the prefetch of that same step begins. A
fast continuous drag is unchanged in kind: each request supersedes the last and
the player pays one build after they stop. Six of the eight steps at Mars and
five of the eight at Venus and Uranus were filled by a prefetch *during the
drag*; with the plot's two, seven or eight arrived from the cache, and one step
at Venus and one at Uranus had to build.

**What the player sees.** The handle moves and the route follows on the next
frame for the steps the prefetch has filled — the first two after a plot, and a
small nudge back to a step already visited. The worst-case wait of about a second
at the first step above the floor is gone. The plot itself is unchanged; it pays
two extra background builds (about 1.3 s in total at Mars) **after** the route
appears, on the worker, so the frame does not wait and the plan the plot
published does not move.

**Equality.** Prefetch changes no plan: the tests show a drag to step 1 publishes
the plan built at step 1, a prefetch publishes nothing, and a real retime arriving
mid-prefetch still publishes its own duration, waiting one in-flight build plus
its own. No pin, tolerance, gate, seed, or window rule moved, and the floors are
the step-3 anchors.

## Step 5: Begin flies the fresh preview (2026-11-25)

The benchmark's Begin phase was the largest wait a player met after the plot:
**Earth → Mars 10.1 s against a 4.3 s plot**, Venus 4.6 s, Uranus 1.7 s. The
session already called the preview valid for `PreviewStaleFraction` (1%) of the
flight time — about **4 h** on the Mars minimum — and the benchmark advanced the
clock only **3 h**. The replan was a caution, not a requirement: it reproduced a
plan the HUD was still advertising, and paid a second plot for it.

### Candidate 1, seeding the replan, was measured and dropped

The first try was to carry the preview's pin into Begin's `PlanFastest`, so the
moved-date certificate would close without the full-field continuation. It does
not reach the case:

* At Earth → Mars the preview is the **burn-only crossing**, and that plan carries
  no pin at all (`PinSeed.IsValid == false`); the preview has nothing to offer.
* Taking the **epoch coast floor's** own pin instead (16.84485 d) and seeding the
  moved-date certificate made Begin **slower**: **11,161 ms against 9,785 ms**,
  with **5 seed fallbacks**, and it still spent 3 certificates and 7 full-field
  probes. The pin does not fit the moved-date basin.
* Uranus, whose preview *is* the coast floor and does carry a pin, moved only
  **1,786 → 1,648 ms** — inside the instrument's spread.

Begin's 10.1 s is the coast floor's continuation at the moved date: inside
`PlanFastest` the coast floor alone was **8.3–9.0 s**, with 3 certificates, 22
fast probes, 7 full-field probes and 1 pin retry. No seed avoids that; the
session should not be replanning at all inside its own freshness window.

### The rule

`FlightSession.Begin` now flies `Preview` itself when all of these hold:

* the preview is for the same target and is feasible;
* the plan's drive matches the planner's current level, and no preview rebuild or
  slider retime is waiting to be published;
* the clock is within the session's own freshness window:
  `0 ≤ now − PreviewJulianDate ≤ PreviewStaleAfterDays`.

The date window **is** the deadband. An exact date match would throw the drawing
away on the next frame, and a second position deadband would be redundant: the
only way an idle ship moves between plot and Begin is the coast that same window
bounds, and a place, teleport, cancel, style change or level change discards or
rebuilds the preview. Begin therefore **adopts** `Preview.DepartureState` — the
ship returns to the state the plan was certified from — rather than comparing
the current state with it. There is no second plot and no re-time: the plan, its
delta-v and its arrival date are the ones already on screen. Past the window
Begin replans exactly as before, which is what the `Preview, stale · replot or
begin anyway` note promises.

The clock is not rewound. The flight starts at the plotted departure and the
first `Advance` carries it to the current date, so at most 1% of the trip passes
in that catch-up. The cached windows stay valid in the reuse branch because the
departure did not move; the replan branch still clears them.

### The benchmark

`tools/bench.sh`'s Begin phase now calls `FlightSession.Begin` itself on a
preview plotted at the epoch, three hours before the moved date, so the phase
measures the player's press rather than a copy of the planner call. The plot and
the retime that set the preview up are untimed, and the session's window cache
makes the repeats free. Both runs are on the same machine, Unity version and warm
test project, on 2026-11-25; milliseconds, median of three.

| Route | Plot | Begin | Begin @max | Begin total |
|---|---:|---:|---:|---:|
| Earth → Mars | 4,324 → 4,319 (−0.1%) | **10,064 → 0** | 285 → 0 | **10,353 → 0** |
| Earth → Venus | 10,669 → 10,668 (0.0%) | **4,573 → 0** | 499 → 0 | **5,068 → 0** |
| Earth → Uranus | 2,164 → 2,181 (+0.8%) | **1,743 → 0** | 523 → 0 | **2,266 → 0** |

Every cell that Begin does not touch is inside the **2.5%** repeat spread. The
Begin itself is one plan adoption and an `Autopilot` construction, which the
instrument reports as **0 ms**. The flown plans are the drawn ones:
16.48669 d, 14.10909 d and 92.13088 d, not the replanned 16.59252, 14.23401 and
87.21140 d, and their arrival dates are the previews' — earlier than a replan
would have given, because the fresh minimum also moves with the date.

### What did not move

No floor, anchor, tolerance, gate, seed, cold pass cap, prefetch policy, or
window rule changed. The three floors are still Mars **16.84485 d**, Venus
**14.31827 d**, and Uranus **92.13088 d**; the six fixed-duration Δv anchors are
unchanged. The stale path is the old code, unchanged, so a stale Begin still
flies the fresh minimum rather than the preview's number. The benchmark's
committed baseline was re-recorded for the new phase meaning, so a later run that
reintroduces a Begin replan reports the full rise instead of hiding it under a
stale phase definition.

# Where it lives

| Concern | Code |
|---|---|
| Begin on a fresh preview | `FlightSession.Begin`'s reuse branch, `FlightSession.CanFlyPreview`, `FlightSession.StartFlight`, `TrajectoryPlan.DepartureState` |
| Fast peak, screen, fast build mode | `TripPlanner.BreakPeakMps2`, `BreakScreenMargin`, `Build(..., fast: true)`, `MeasureFast` |
| Full-field probe, certificate, and the continuation | `TripPlanner.Build(..., probe: true)`, `ProbeDepartureSamples`, `MaxFloorCertificates`, `PlanBurnCoastBurnMinimum`'s certificate loop, `BuildProbeAtDuration` (diagnostic) |
| The certified pin's pass cap and its retry | `TripPlanner.DefaultOuterPasses`, `RetryOuterPasses`, `Build`'s certified burn–coast–burn branch, `BuildResult.PinStalled` |
| Warm start | `PinSeed` (its `MaxRelativeGap` and `Covers`), `TripPlanner.SeedOuterPasses`, `ProbeSeedOuterPasses`, `BuildWithRetry`'s seeded attempt, `BuildBurnCoastBurn`'s seeded pass 0 and approach, `BuildResult.Seed`/`Built`/`PinSettled`, `TrajectoryPlan.PinSeed` |
| Floor search, and the builds it must not repeat | `TripPlanner.SearchFloor` (optional `tried` map and `probe` mode), `FastProbeBurnSamples`, `FastProbeOuterPasses` |
| Full-field burns | `FiniteBurnArc.Create`/`Simulate`/`SimulateBackward`/`SimulateUntilRadius` with the optional `IGravityField`, `TripPlanner.BuildBurnCoastBurn`'s `burnGravity`, `PinnedDepartureSamples`, `BrakeSamples`, `TrySolvePinnedDepartureWithFallback`, `AppendHybridCapture` |
| Cache | `FlightSession.WindowFor`, `TryGetCachedWindow`, `TryGetCachedRetime`, `CacheRetime`, `TryGetNearestRetimeSeed`, `RetimeSeed`, `SeedExcludedLowFraction`, `SetPreviewDuration`'s floor reuse |
| Prefetch | `FlightSession.PlotPrefetchSteps`, `DragPrefetchSteps`, `ArmPrefetch`, `ScheduleDragPrefetch`, `SchedulePrefetch`, `EnqueuePrefetch`, `BuildPrefetch`, `PrefetchRequest`, `PrefetchEnabled` (diagnostic), `IsPrefetchPending`/`QueuedPrefetchSeconds` (diagnostics) |
| Retime and route planning | `FlightSession.RequestPreviewDuration`, `PlotAsync`, `SetArrivalStyle`, `SetBurnLevel`, `SetPreviewDuration`, `TryApplyCompletedRetime`, `TryApplyCompletedPreview`, `TakePreviewFailure`, `PendingPreviewSeconds`, `PlannerLoop`, `BuildRetime`, `BuildPlotWindow`, `BuildRebuild`, `StartPlannerWorker` |
| Handover and teardown | `SolarSystemBootstrap.ApplyRetimeIfReady`, `FlightSession.Dispose` |
| Build metrics | `TripPlanner.Metrics`, `PlanMetrics`, `RouteBuildMetricsTests` |

# Verification

`BurnCoastBurnTripPlannerTests` covers the fast-vs-full peak, the unchanged plan
anchors, the 5% screen accepting no over-thrust break, the just-below floors
still rejected, the floor search's returned plan being **certified** (finite
clearance and measured delta-v on every arc, every seam inside the gate) while a
`BuildProbeAtDuration` probe reports an infinite clearance and no coast delta-v,
plus every reported burn's acceleration being the summed field plus its thrust
and a Sun-only field moving the plan.
`FiniteBurnTests` covers the arc through an SOI against an independent RK4, the
two-body agreement where the third bodies are negligible, and the reference body
being a label. `FlightSessionTests` covers the cache and the background planner,
including latest-wins with a first build in flight, background equals
synchronous, the previous preview staying published, a synchronous retime
superseding an outstanding ask, a discard dropping one, a retime to the floor
reusing the window on both the synchronous and the background paths, and
`Dispose` stopping the worker. `FlightSessionTests` also holds Begin's reuse
contract: inside the freshness window it flies the same plan instance from the
plotted departure with `TripPlanner.PlanFastest` never called, past the window it
replans at the current date and flies the fresh minimum, and a Begin for another
target never flies the preview. `BootstrapSmokeTests` pins the same pair through
the real composition root. `SolarSystemHudTests` and `BootstrapSmokeTests`
pump the real handover through the frame loop. `FlightSessionTests` also holds
the prefetch's contract: a plot fills the two steps above it and none below the
minimum, a drag publishes the prefetched neighbour with no build, a prefetch
never publishes by itself, a discard drops the queue, and an ask arriving
mid-prefetch waits for that one build and its own. `WarmStartTests` holds the warm
start's own contract: cold and seeded builds agree to four decimals of delta-v
and inside the 1 km / 1 m/s gate over six slider positions at Mars, Venus and
Uranus, the seeded retime costs fewer pin passes at the same duration, the
session hands the nearest cached plan's seed over, a wrong seed is abandoned and
returns the cold plan, the three floors are the anchors, and the unseeded slider
fraction is the HUD's. `RouteBuildMetricsTests` prints
the retime and first-plot split — pin passes, brake integration, the reported
512-sample arcs, and allocation — and asserts only the counts, the phases
belonging to the call, and the Mars floor; it never asserts a time. See
[Testing and verification](/technical/testing.md#numerical-references-at-the-epoch).

The design and the numbers for the profile are in
[Burn–coast–burn trips](/simulation/burn-coast-burn.md); the slider's behaviour
is in [The flight session](/technical/flight-session.md#plot-route-then-begin).

## Step 6: the departure split search (2026-11-26)

The departure climb split chooses the escape conic's hyperbolic excess speed
that minimises the plan's total delta-v at the requested duration
([ADR-022](/decisions/adr-022-departure-split.md)). Step 2 costed a candidate
with a **fast probe build** (its own pin loop) and eleven of them took about
**0.6 s** per search. That cannot ship: the floor search calls `Build` on every
probe, so the plot would pay it more than twenty times.

**The rank-only cost.** The geometry every candidate shares — the capture chain,
its entry state, the bands and the departure body — is built once. A candidate
is then costed with **one climb solve and one Lambert solve**: the break's
integrated delta-v against the departure body, the departure burn's change from
the conic's ceiling state to the coast's departure velocity, and the brake's
change from the coast's arrival velocity to the chain's entry velocity. The
capture's own cost is common to the candidates and is left out. The grid is
`0, 1, 3, 6, 10, 16` km/s and one refinement round probes the two midpoints
beside the winner. A search is **4–7 ms**, about 1/100th of the full cost, and
it chooses the full search's excess speed or one grid step away at 8, 18, 30 and
90 days and across sixteen route/duration cases.

**The floor search's two retries.** The much shorter fast end exposed two
solver stalls that the old floors did not:

* a refused certificate is retried as a **certified** build 0.2% and 0.5% above
  before a full-field probe bisection. The fast/full gap at the fast end is a
  fraction of a percent (the full-field break is a hair longer, so the climb
  misses the available time by seconds), and a certificate is an answer, not a
  probe. Mars 0.3 g's floor search fell from 9.4 s to 2.9 s with this retry;
* the pinned departure solve retries **once** from a 1% longer burn when its
  damped Newton stalls with a residual inside ten tolerances. The tolerance and
  the chain gate do not move, and the retry is what lets the cold and seeded
  builds agree at Uranus's fast end. It also found a shorter Uranus floor
  (**37.00540 d** at 0.3 g, 28.18209 at 1 g) after the change.

**The plan moves.** Every coast floor fell: Mars 0.3 g 16.84485 → **7.16751 d**
(1,070.1 km/s), Mercury 1 g 14.06070 → **3.67616** (1,649.4), Venus 0.3 g
14.31827 → **4.20901** (588.3), Jupiter 0.3 g 23.73299 → **13.58298** (2,133.8),
Uranus 0.3 g 92.13088 → **37.00540** (2,004.9) and 1 g 57.02223 → **28.18209**
(2,483.4). The window is three times the new floor, not the planner's true limit:
the planner accepts much longer trips in synodic bands, but growing the window to
that limit gave Mars 7.17–294.92 d and Uranus 38.38–2,086 d and took the retime
and drag phases with it. The burn-only crossing keeps the parabolic climb and is
now the **longer** plan, so the coast floor is the nav minimum and the
short-coast gap is empty.

**Benchmark.** `tools/bench.sh`, before (2026-11-25) and after (2026-11-26),
median of three. Milliseconds; the delta is after against before.

| Route | Plot | Retime mid | Retime max | Drag median | Drag worst | Begin total |
|---|---|---|---|---|---|---|
| Earth → Mars | 4,136 → **3,513** (−15.0%) | 473 → **572** (+21.0%) | 379 → **487** (+28.3%) | 377 → **438** (+16.2%) | 392 → **1,204** (+207.1%) | 0.07 → **0.07** (+4.6%) |
| Earth → Venus | 10,323 → **2,798** (−72.9%) | 487 → **571** (+17.3%) | 485 → **467** (−3.7%) | 376 → **438** (+16.4%) | 420 → **562** (+33.9%) | 4.65 → **4.19** (−10.0%) |
| Earth → Uranus | 2,120 → **3,980** (+87.7%) | 512 → **526** (+2.9%) | 501 → **612** (+22.3%) | 379 → **504** (+33.2%) | 382 → **541** (+41.6%) | 0.06 → **0.06** (−2.1%) |
| Venus → Earth | 431 → **10,234** (new) | — → **36** | — → **750** | — | — | — → **4,697** |
| Uranus → Earth | 513 → **39,026** (new) | — → **665** | — → **614** | — | — | — → **3,026** |

The shape is the split's trade, not a regression in the search. The floor is
half the old one, so the fast-end plans have **longer fixed burns** — at Mars the
7.17-day floor's departure burn and brake are 2.0 and 2.1 days, against about 0.4
and 0.5 at the old 16.8-day floor — and one certified build of them costs more.
The retimes at the new window's middle (14.3 d at Mars, against 33.7 before) and
the drag's first steps sit in that regime. The Uranus plot pays a harder floor
search at 37 d (the fast model cannot place the departure burn at many probes
until the bracket reaches the floor). The two reverse routes were **refused** by
the old profile and are now real plots: a new capability, not a slower refusal.
The three-hour `Begin` staleness is the benchmark's stress gap: at a 7.17-day
minimum, 3 h is more than the preview's 1% freshness, so `Begin` replans. The
player's real preview is minutes old.

The committed baseline was re-recorded for the new floors, the new window and
the newly feasible reverses. The search itself is faster; a phase whose duration
changed is compared with a different build. The 25% threshold still guards the
search cost, and the search's own line is the **4–7 ms** rank-only choice, which
is far inside it.

## Step 7: the full-blast grid (2026-11-27)

The nav minimum now searches five escape excesses and certifies the winner
([ADR-025](/decisions/adr-025-full-blast-route.md)). The search is cheap by
construction: each candidate is one fixed-date seam solve on the two-body field
at 32/64 samples and a 50 km / 50 m/s gate, and only the winner is rebuilt with
the summed field and the 1 km / 1 m/s gate. The grid therefore costs five probes
plus one or two certified builds, not five certified crossings.

**Unity 7 Editor, same machine and epoch, median of three.** This is the
re-recorded `planning-benchmark-baseline.json`; the player is about 3.7× faster
than the Editor on the same plans.

| Route | Plot | Window | Note |
|---|---:|---|---|
| Earth → Mars | 3,132 ms | 6.66965–21.50253 d | the clean case; 2,007 ms before the route |
| Earth → Venus | 2,766 ms | 3.93440–12.62702 d | 1,645 ms before the route |
| Earth → Uranus | 4,748 ms | 37.00540–111.01619 d | the fallback; 2,369 ms before |
| Venus → Earth | 38,628 ms | 2.04971–22.31016 d | the cap build dominated before ADR-026 |
| Uranus → Earth | 36,600 ms | 64.15472–176.42547 d | 23,681 ms before the route; the cap build dominated before ADR-026 |

The grid adds about **1.1–2.5 s** to a clean first plot in the Editor: the coast
floor's own build (about 2 s, unchanged), five cheap probes, and the certified
winner. The two reverse routes paid a multi-week cap build and were the
[reverse-route plot cost](/production/roadmap.md) follow-up, not the grid;
[ADR-026](/decisions/adr-026-window-probes-the-coast-profile.md) removed that
cost on 2026-11-27 (below). The first plot of a route is still the
dominant cost, and a repeat plot at the same date is a cache hit; the drag
median stays 267–304 ms because the prefetch fills the neighbours and the cache
answers the steps.

The **window probe now anchors to the coast floor**, so the plot pays the cap
build the player's slider will use. Before that fix the benchmark anchored to the
full-blast minimum, and Venus → Earth's cap was refused at the minimum's 3×, which
made its plot look smaller and its slider a single point.

## The reverse-route window probe (2026-11-27)

The last follow-up from the departure split was the reverse-route first plot.
The window, not the floor search, was the cost: the cap is three times the coast
floor and is refused, so the bisection adds six more builds. Each build called
`PlanAtDuration`, which on a refused coast tries the **short-coast rescue** — a
burn-only moving-target solve at the probe's date. Above the coast floor the
rescue has no gap to fill, so a refused probe spent seconds answering a question
it had already answered.

Measured on Venus → Earth at the epoch, 1 g, conic capture, Release harness:
the 41.99559-day cap cost **5.92 s** with the rescue and **0.18 s** without; the
three refused bisection probes cost **2.2–2.5 s** each, while the accepted
probes, where the rescue never ran, already cost **0.17–0.18 s**. The window
reproduced the Editor's 22.31016-day slow end exactly, so the mechanism was the
cause, not a runtime difference.

The window now probes the coast profile directly
(`TripPlanner.PlanCoastAtDuration`, [ADR-026](/decisions/adr-026-window-probes-the-coast-profile.md)).
`PlanAtDuration` keeps the rescue for player-requested durations, so the
short-coast gap below the floor still fills. The window ends are unchanged:
Venus → Earth **2.04971–22.31016 d**, Uranus → Earth **64.15472–176.42547 d**.

**Unity 7 Editor, same machine and epoch, median of three:**

| Route | Plot before | Plot on the unmodified tree | Plot after | Window |
|---|---:|---:|---:|---|
| Venus → Earth | 38,628 ms | 53,840 ms | **11,194 ms** (−79.2%) | 2.04971–22.31016 d |
| Uranus → Earth | 36,600 ms | — | **10,577 ms** (−71.1%) | 64.15472–176.42547 d |

The committed baseline was recorded when this machine ran about 39% faster: the
unmodified tree plots Venus → Earth in 53,840 ms, and every unchanged retime and
Begin phase moves by the same factor, which is why they read as regressions. The
same-tree comparison is the controlled one. Both window ends are exactly the
values the baseline recorded, so the fix removed work rather than choices. The
remaining plot is `PlanFastest`: the coast floor search and the full-blast grid,
untouched by this change.

The mid-retime refusal is untouched: Venus → Earth at 12.18 d is below the
floor, so the rescue still runs and costs about 1.9 s in the harness to refuse.
That is a player request where the short coast belongs, not a window probe.

## The planet-to-planet plot matrix (2026-11-27)

The six-route benchmark measures Earth departures and three reverses, so a
report of refused routes and long plots while flying between the other planets
had no instrument. `tools/dotnet-bench.sh --matrix` is that instrument. It plots
every major planet from every other one on the **plain .NET host** — the same
Core and Simulation sources, no Editor in the loop — and writes a dated table
beside its JSON.

**Method.** Eight planets and 56 ordered pairs at JD 2461359.5 with conic
capture. A cell is the pair the session's **first preview** runs:
`PlanFastest` plus the cold window build (`MaximumPreviewSeconds`). Earth leaves
from the **Gateway** station, the anchor the six-route benchmark uses; the other
seven leave from the conic parking orbit a capture parks in, with the orbit's
phase prograde to the planet's own flight. The level is the player's **0.3 g**
default, and a refusal is retried at **1 g**, the level the existing reverses
already use where 0.3 g cannot lift out of the well. Each cell is the median of
three after one untimed call. The JSON keeps every cell's floor, window, refusal
reason, **refusal class**, `PlanMetrics` phase split, build counts and pin
passes. The class is the typed `CoastRefusal` the plan carries beside its
sentence ([Burn–coast–burn trips](/simulation/burn-coast-burn.md#the-typed-refusal)),
so the 25 refusals can be read and branched on without parsing prose; the
`--probe` line prints the same class with the Lambert transfer angle and the
climb's available and needed seconds.

Recorded **2026-11-27 18:56 UTC**, plain .NET 10.0.14 Release on the M4 Max,
median of three. Milliseconds; `*` is a 1 g plot after the 0.3 g attempt
refused; a dash is the same planet.

| From \ To | Mercury | Venus | Earth | Mars | Jupiter | Saturn | Uranus | Neptune |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| **Mercury** | — | refused | refused | 753 ms | 1,270 ms | refused | refused | refused |
| **Venus** | 861 ms* | — | 2,227 ms* | 868 ms* | 1,518 ms* | refused | refused | refused |
| **Earth** | 765 ms | 799 ms | — | 928 ms | 1,161 ms | refused | 1,393 ms | refused |
| **Mars** | 853 ms | 1,410 ms | refused | — | 3,272 ms | refused | refused | refused |
| **Jupiter** | refused | refused | refused | refused | — | refused | refused | refused |
| **Saturn** | 2,424 ms* | 2,886 ms* | 3,626 ms* | 2,248 ms* | 1,031 ms* | — | 2,293 ms* | refused |
| **Uranus** | 2,714 ms* | 1,932 ms* | 1,391 ms* | 1,139 ms* | 955 ms* | refused | — | refused |
| **Neptune** | 2,532 ms* | refused | 3,136 ms* | 2,039 ms* | 794 ms* | 1,290 ms* | 1,235 ms* | — |

**Ten pairs plot at the default 0.3 g, 21 more at 1 g, and 25 refuse at both.**
The matrix is therefore a map of where the planner fails as much as of what a
plot costs. The refusals fall into two messages:

* **Seven Jupiter departures** refuse because the **escape climb or the brake
  alone wants the whole trip** at the 9.7 m/s² level: Jupiter → Earth at 200 d
  needs 234.0 d for the climb, and at 400 d the brake still wants all 399.9 d.
  That is a thrust limit, not a search setting: the fix is a stronger torch or a
  different departure scheme, not a longer seed.
* **Eighteen coast refusals** report *no prograde short-way Lambert transfer*
  with a transfer angle between 6.9° and 111.3°, all under the 180° the message
  says the coast needs. **Mars → Earth** is the documented growth-cap case: a
  fixed **90 d** build plots at 46,827 m/s, the feasibility the roadmap records,
  so the floor search's twelve 20% steps never reach a feasible trip. The rest do
  **not** follow that story: Earth → Saturn still refuses at a fixed **400 d**
  (37.1°), and Earth → Neptune at 400 d (58.0°), at both 0.3 g and 1 g. The
  seed is not the whole cause there, and the refusal needs its own
  investigation. Phase 2's geometry scan is that investigation; the flips and
  the remaining far windows are in [the geometry
  scan](#the-geometry-scan-2026-11-27).

### Where the time goes

Over the 31 plots that succeed, the median is **1,044 ms**, the coast floor is
**57%** of the wall time and the full-blast crossing is **36%**; the window
build and the seam arithmetic are the remaining **7%**. The split follows the
route family:

* **Inner departures are coast-floor bound.** Mars → Jupiter is the slowest
  clean cell at **3,272 ms**, and the coast floor alone is **2,911 ms** (89%);
  the full-blast search adds 273 ms. Earth → Jupiter (1,161 ms) and Earth →
  Uranus (1,393 ms) are the same shape.
* **Outer departures are burn-only bound.** Venus → Earth, Saturn → Mercury and
  Uranus → Mercury spend most of their time in the full-blast seam and search —
  1,036 ms of Venus → Earth's 2,227, 1,613 of Saturn → Mercury's 2,424 — because
  their coast floor is short (279–320 ms) and the 1 g crossing is the expensive
  part.

**Credited work.** Mars → Jupiter's 3,272 ms carries **301 pin passes** (6
certified builds, 17 fast probes, 10 certified burn arcs over 5,120 samples).
Earth → Mars is the lightest clean cell at **928 ms** with 166 pin passes, and
Venus → Earth's 1 g plot pays **10 certified builds** and a 913 ms seam solve
for a 319 ms coast floor. A cost cut has to pick the family it is cutting.

So there is no single hot spot to fix. A first plot pays a coast floor *and* a
full-blast search, and which one dominates depends on where the ship starts.
The refusal classes above are a bigger problem than the milliseconds: 25 of 56
pairs never reach the window at all.

**Caveat.** The Editor was open and a parallel Unity suite was running on other
cores, so the load average sat between 7 and 13. The same session's `--micro`
probe read **200 ms** for the vector loop against the documented **184**, about
9% slow, so the table is close to a quiet machine rather than 2× off. The phase
*shares* are the stable part, and the Editor's own numbers are about 3.7× these
— which is why a plot reads as several seconds while flying in the Editor and
one to three in the player.

## The geometry scan (2026-11-27)

Phase 2 of [the route-options plan](/production/route-options-plan.md) closes the
short-way refusals that are only a **timing** fault. The coast's Lambert solve
needs the target 0–180° ahead of the fixed departure point about the ecliptic
pole. When the floor search's last probe finds the target behind, the search has
no way to know that the same trip plots a few days or months later: its 20%
growth steps walk the duration upward, not the target's phase.

**The scan.** `ShortWayWindowScan` samples the target's heliocentric position at
**64** candidate arrival dates across one target orbital period, starting one
sample past the duration the search last asked for, and returns the first date
whose short arc is prograde:

```text
Dot(Cross(departurePosition, targetPosition), Up) > 0
```

A pair within `NearCollinearSine = 1e-3` (about 0.06°) is rejected, because the
cross product's direction is noise there and the first degrees of a window are
not a usable Lambert arc. Each sample is one `ComputeState`; the scan builds no
plan. It runs **only** on a plan the search already refused with
`CoastRefusal.ShortWayGeometry`, so no successful plan and no other refusal
touches it.

**The seed.** SearchFloor's own bracket is reused. When the window is inside the
growth cap, the bracket is seeded at the window duration times
`GeometrySeedMargin = 1.05` and the normal growth, 15% walk-down, bisection and
certificate follow. The 5% margin is measured, not the crossing itself: Mars →
Earth's first prograde sample is **55.96 d** and 54 d refuses, so the seed at
**58.76 d** is what lets the walk-down find the **54.32 d** floor. Neptune →
Venus's sample is **188.63 d** and the seed at **198.06 d** reaches the
**185.81 d** floor. No second search algorithm and no tolerance moved.

**The cap.** The guard is the growth loop's own reach from the duration the
search reached: `max(estimate × 1.2, 1 s) × 1.2¹²`, the last probe the loop can
ask for. A window beyond it is not chased; the original refusal is returned
with the date. The cap is computed from the **last requested duration**, not the
initial kinematic seed, because the scan is for the next window after the one
the search just missed. That matters at Neptune → Venus: the initial 20.4 d
probe is already prograde-short, but a trip at 20 d cannot climb; the usable
window after the 181.6 d probe is 188.6 d. The 5% margin and the walk-down then
find the measured 186 d plan.

**The metadata.** `TrajectoryPlan.NextWindowJulianDate` is the date (NaN when
none) and `NextWindowKind` is `None` or `ShortWayGeometry`. A feasible plan
carries `None`. The flight report adds `next short-way window: <date>` for a
refused plan with the metadata, and the refusal sentence, so a refused preview
says both why it cannot fly and when the geometry returns. It does not promise
a plan at that date; the next-window route candidate is Phase 5's.

**Measured flips.** The matrix at JD 2461359.5, plain .NET Release, median of
one: **36 plots and 20 refusals**, against 31 and 25 before. Five cells flip
from refused to plot, and every cell that plotted before keeps its level and
floor:

| Cell | Level | Published floor | Coast floor |
|---|---|---:|---:|
| Mercury → Venus | 0.3 g | 72.46 d | — |
| Mercury → Earth | 0.3 g | 83.00 d | — |
| Mars → Earth | 0.3 g | **6.59 d** | **54.32 d** |
| Venus → Uranus | 1 g | 692.36 d | — |
| Neptune → Venus | 1 g | **185.81 d** | **185.81 d** |

Mars → Earth's matrix cell publishes `PlanFastest`'s full-blast crossing at
6.59 d, not the 54.32 d coast floor the geometry seed found; the probe at the
floor is the anchor. The coast floor of each seeded route is the certified plan
the search returns: 54.32469 d, **97,157.7 m/s**, 9 arcs, 319 km clearance at
0.3 g, and 185.81001 d, **981,499.9 m/s**, 8 arcs, 303 km clearance at 1 g.

**Still refused, with a date.** Thirteen of the twenty refusals now carry a
`ShortWayGeometry` window; the other seven are the Jupiter departure fault. The
far anchors are Earth → Saturn, next window **2030-05-14 02:43** (1,276.67 d
after the epoch, against a 1,071.86 d cap), and Earth → Neptune, **2050-07-22
15:58** (8,651.0 d against 1,941.4 d). Their original sentence and class stand.

**The common path is unchanged.** The scan costs 64 `ComputeState` calls on a
refused geometry route and nothing on a successful one; `Plan`, `PlanFastest`,
`PlanAtDuration`, the window probes, the fixed-duration anchors and every plan
that plotted before are byte-for-byte on their old paths. The matrix run itself
is slower — **120 s** in this session — only because the refused geometry cells
now pay their seeded searches; the successful cells are unchanged.

## Step 8: the plot's start trip and the wider prefetch (2026-11-27)

**The start trip.** A plot used to publish the window's minimum, so the handle
opened on the left edge and the first drag towards a slower trip was always a
build. It now publishes the **start trip**: `PlotStartSteps = 8` of the
control's 63 intervals above `PreviewMinimumSeconds`, about **12.7%** of the
window. The handle has room to move either way from the first frame, and the
route no longer sits on the window's boundary. The start trip is also clear of
the two lowest steps, which are never seeded.

The build sits inside the plot, after the window solve: one warm
`PlanAtDuration` at `minimum + 8·(maximum − minimum)/63`, seeded from the floor
plan and cached like a retime. The route therefore appears one warm build after
the window alone — about **0.34–0.45 s** at Mars from the Step 4 table — and a
repeat plot or a prime adoption reuses the cached plan.
`FlightSession.PreviewStartSeconds` is the duration the Plot click treats as
the default; Replot replans only when the published trip is more than half a
slider step away from it.

**The wider prefetch.** After a plot the session queues **six steps each side**
of the start trip, so steps 2–14 are filled on a default plot and step 1 clamps
away at the minimum. During a drag it queues **twelve steps in the direction of
travel**, not three. The direction is still inferred from the step index
against the last accepted ask, and the worker's priority rule, the seeding, the
cache key, and the **64-slot** bound are unchanged.

**The cost is background work.** At about 0.35 s a warm step, a plot now leaves
about **4 s of prefetch** on the worker after the route appears, against the old
policy's two upper steps (about 0.7 s). A drag leaves up to about **4 s** behind
the handle when it stops. None of it blocks a frame: a real retime clears the
unstarted queue and waits at most for the one item already building. The table
in [Step 4](#step-4-prefetching-the-sliders-neighbours-2026-11-25) measured the
two-and-three-step policy, so its timings describe that queue, not this one.
`PlanningBenchmark` now starts its drag at the plot's start step rather than the
window minimum; its live numbers should be read against the same policy.

**Verification.** `FlightSessionTests` pins the eight-step start trip, the six
neighbours each side of it, the twelve-step drag queue, and a drag that
publishes a prefetched neighbour with no build. `SolarSystemHudTests` and
`BootstrapSmokeTests` pin the handle's opening position and the start trip
through the real HUD. `tools/check.sh --changed` passed the fast gates and both
Unity suites with 0 failed and 0 skipped.

## Step 9: the second burn may accelerate (2026-11-27)

**The search, not the physics.** A coast that arrives slower than the target's
frame used to refuse with `CoastRefusal.BrakeDirection`. The second burn's
direction is already a free fixed inertial direction the pin solves, so the
refusal was a **seed basin**: the pin starts retrograde, and a prograde answer is
outside the basin that seed opens. The variant starts the same pin along the
arrival velocity instead and suspends the deceleration test for that one build
(`TripPlanner.BuildBurnCoastBurn`'s `accelerateSecondBurn`). Nothing else moves:
the same split, the same climb, the same departure solve, the same tolerances,
the same 1 km / 1 m/s chain gate, and the same measured clearance, peak and
delta-v.

**Where it runs.** `PlanAtDuration` only, and only after the default build
refused with `BrakeDirection`; a feasible variant replaces the refusal, a
different refusal class never starts it, and the short-coast rescue still follows
on the conditions it had. `PlanFastest`, `Plan`, the floor search,
`PlanCoastAtDuration` and the default `Build` are untouched, so the plot matrix
and every existing anchor are unchanged. The variant takes no pin seed: a seed
belongs to the deceleration basin.

**Measured**, one warm .NET Release probe each, before and after:

| Probe | Before | After |
|---|---|---|
| `Mercury → Venus`, 35 d, 0.3 g | refused `BrakeDirection` | **35.00000 d, 105,152.2 m/s, 2.9420 m/s² peak, 9 arcs, 303 km clearance**, sense `Accelerate` |
| `Mercury → Earth`, 60 d, 0.3 g | refused `BrakeDirection` | **60.00000 d, 113,396.3 m/s, 2.9420 m/s² peak, 9 arcs, 319 km clearance**, sense `Accelerate` |

Both probes still report the coast build as `BrakeDirection`: the window probe
is deliberately unchanged, and only the full build takes the variant. The probe
line now carries the peak, the arc count, the clearance and the second burn's
sense so a refusal is classified and a plan is characterised in one pass.

**Matrix unchanged.** `tools/dotnet-bench.sh --matrix --runs 1` still reports the
same 31 plots and 25 refusals, because the matrix plots through `PlanFastest`.

## The Jupiter departure: diagnosed, and the grid is not the lever (2026-11-28)

Phase 4 of [the route-options plan](/production/route-options-plan.md) asked to
diagnose the seven Jupiter refusals before choosing a fix. The probe at the
epoch says two things were wrong with the report and one thing is wrong with the
physics.

**The report.** `Jupiter → Earth` at 1 g, 200 d, returned
`CoastRefusal.Climb` with the break at the whole-trip cap: **17,272,610 s,
1,357 turns** of the parking orbit, so the sentence said the break alone needed
199.91 d. At 400 d it was **34,552,610 s, 2,715 turns** and 399.91 d. The trip
cap is the solver's no-crossing answer, not a break duration.

**The proposed clamp does not fit the evidence.** Honest forced climbs sweep
several turns: the Mars 54.32469 d floor's 13 km/s climb breaks for **18,306 s,
2.478 turns**, and the longest break in the 36-plot matrix is **10.44 turns**.
A cap at half a period moves the Mars floor; a cap above 10.44 turns does not
prevent wrapping. The shipped rule is therefore: the solve keeps its whole-trip
cap, so honest breaks are unchanged; a solve that never crosses **refuses** and
reports a break bounded to **half the ship's parking period**. The split's
rank-only cost also rejects a candidate whose break did not cross, so the search
cannot pick an unflyable excess speed and then fly it.

**The physics.** With the endpoint rotation removed entirely from
`BreakEndpoint`, Jupiter still returns the trip cap. The break is not failing
because it wraps: the conic parking orbit at **80,400 km** has **19.6 m/s²** of
local gravity against a **9.7 m/s²** drive at 1 g. No quintic break can fall
below the drive there, and no excess speed helps — the 16 km/s grid point
already fits the 200 d escape conic in about **34 d**, and a larger v∞ raises the
break's speed change and its peak. The extended split grid and its time-aware
cost were therefore not built: the base grid has a candidate that fits the time,
and the break fails before the conic is reached.

| Probe, 1 g | Before | After |
|---|---|---|
| `Jupiter → Earth`, 200 d | `Climb`, break 17,272,610 s (1,357 turns), “break alone needs 199.91 d” | `Thrust`, “stays above the 9.700 m/s² drive after 0.5 of Jupiter's parking orbit (0.07364 d)” |
| `Jupiter → Earth`, 400 d | `Climb`, break 34,552,610 s (2,715 turns), “break alone needs 399.91 d” | `Thrust`, same bounded break, 0.07364 d |

**The matrix.** `tools/dotnet-bench.sh --matrix --runs 1` is **36 plots /
20 refusals both before and after**. No cell that plotted before stopped
plotting, and every plotted floor is byte-identical. **35 cells change their
refusal class and sentence** from `Climb` with the wrapped whole-trip cap to
`Thrust` with the honest half-period break — the 0.3 g attempt at Venus,
Saturn, Uranus, Neptune and Jupiter, plus Jupiter's 1 g retry. Those cells
already refused at both levels or retried to a 1 g plot, and the change is the
message and the class, not the verdict. The 13 next-window refusals keep their
dates.

**Stop.** The phase's exit was at least one Jupiter departure plotting at a
stated level. It does not plot, and the grid cannot make it: the fault is the
departure model, not the split cap. A powered climb (a finite burn spiralling
through the sphere of influence) or a parking orbit at the drive's gravity
ceiling is the next decision; neither belongs in Phase 4, and a powered climb
needs its own concept and ADR. Phase 5 does not start until that decision is
made.

## The powered climb (2026-11-28)

Phase 4b of [the route-options plan](/production/route-options-plan.md) built the
fallback the diagnosis handed on: a **powered climb** for a body whose gravity
exceeds the drive. It is one finite burn, prograde along the instantaneous
velocity, integrated through the summed field from the parking state to the
departure handover ceiling; its duration is the radius crossing, and its end
state starts the existing departure burn. The model and its gates are in [The
powered climb](/simulation/powered-climb.md); the decision is
[ADR-030](/decisions/adr-030-powered-climb.md).

**Selection.** The ballistic build is tried first, exactly as before. The
powered climb runs only after that build refuses for want of thrust, only when
the local gravity at the parking radius exceeds the commanded drive, and only at
**1 g or above**. The level gate is scope: at 0.3 g the spiral would also fly,
but the 0.3 g matrix reaches Venus, Saturn, Uranus and Neptune with its measured
1 g retry, and taking the climb there would move those plots. Jupiter stays
refused at 0.3 g, which the plan allows.

**Probe, 1 g, `Jupiter → Earth`.** One warm .NET Release probe each, before and
after:

| Probe | Before | After |
|---|---|---|
| 200 d | `Thrust`, break bounded to 0.07364 d | **200.00000 d, 1,936,522.2 m/s, 9.7000 m/s² peak, 8 arcs, 319 km** |
| 400 d | `Thrust`, same bounded break | still refused, on the short-way geometry (49.4°), not the departure |

The climb itself is **98,986.4 s (1.1457 d)** and ends at Jupiter's
**49,169,399 km** ceiling. The climb's peak is the commanded level by
construction: the arc is a finite burn, so the plan's measured acceleration
minus gravity is exactly the 9.7 m/s² thrust, and its spend is exactly `a × T`.
The solve and the reported arc use the same start, duration, sample count and
field, so the climb-to-burn seam is structural and the plan closes the same
1 km / 1 m/s chain as every other plan.

**The matrix.** `tools/dotnet-bench.sh --matrix --runs 1` goes from **36 plots /
20 refusals** to **39 / 17**. Exactly **three cells flip**, all Jupiter
departures at the existing **1 g retry**: Jupiter → **Mercury 7.70427 d**,
**Venus 45.52876 d** and **Earth 85.47083 d** (1.24, 1.33 and 1.45 s). Every
cell that plotted before keeps its level, floor, delta-v, arc count and
clearance byte for byte; the **23** Venus, Saturn, Uranus and Neptune 0.3 g cells
that refused and plotted at 1 g are unchanged because the level gate leaves
their 0.3 g refusal alone. The Jupiter row's other four cells still refuse:
**Mars** on the trip time (“the departure burn has no coast”) and **Saturn,
Uranus and Neptune** on the short-way geometry (120.2°, 72.0° and 132.7°, with
their next-window dates now reported). Those four sentences change because the
departure no longer blocks them, not because another route moved. No refusal
sentence outside the Jupiter row changed.

**Cost.** The matrix's summed plot time rises **59.1 → 63.2 s (+7%)** for three
more plots; the extra climb solve is cached per build, so the reference
skeleton's five passes and the pin loop's twelve reuse one solve. The six-route
benchmark has no Jupiter departure case — Earth leaves from Gateway, and Jupiter
is only ever a target — so `tools/bench.sh` has no route whose plot changes.

## The long-way prototype: measured and rejected (2026-11-28)

Phase 3 of [the route-options plan](/production/route-options-plan.md) asked for a
**prograde long-way** Lambert branch, gated on a hard **0.05 AU** minimum solar
clearance, with the plan's own stop condition: if the clearance floor rejects
most long-way arcs, the branch does not ship and the phase reduces to Phase 2's
next-window report. It does. **No planner code changed.**

**The measurement.** A throwaway mode in `tools/dotnet-bench` solved the
zero-revolution prograde long-way arc — the universal-variable solve with the
negative classic A term, `A = −√(r₁r₂(1 + cos θ))` — for the 18 coast-geometry
routes at **400 d**, the duration the plan names. Each departure point is the one
the matrix uses: the **Gateway** station for Earth, the conic parking orbit for
the other seven, at JD 2461359.5 with the orbit's phase prograde to the planet's
flight. The arrival point is the target's state at the epoch + 400 d. Delta-v is
a **rank-only** estimate, the departure change plus the arrival change against
the body velocities; it excludes the planetocentric break and the capture, so it
understates a real plan. Every solution was propagated back onto `r₂` and closed
within 1 km at 400 d, so the geometry is the solver's, not a plotting artifact.
The throwaway was deleted before the commit.

| Route | Short θ | Long θ | Perihelion AU | Min arc AU | Departure Δv km/s | Arrival Δv km/s | Sum km/s |
|---|---:|---:|---:|---:|---:|---:|---:|
| Mercury → Venus | 120.0° | 240.0° | 0.3127 | 0.3179 | 9.7 | 27.7 | 37.4 |
| Mercury → Earth | 19.8° | 340.2° | **0.0341** | **0.0370** | 79.4 | 38.2 | 117.6 |
| Mercury → Saturn | 80.4° | 279.6° | 0.0620 | 0.0676 | 84.1 | 37.3 | 121.4 |
| Mercury → Uranus | 39.0° | 321.0° | **0.0056** | **0.0309** | 126.3 | 83.0 | 209.3 |
| Mercury → Neptune | 101.1° | 258.9° | **0.0232** | **0.0364** | 157.4 | 129.4 | 286.8 |
| Venus → Saturn | 39.1° | 320.9° | **0.0223** | 0.0557 | 67.9 | 38.3 | 106.2 |
| Venus → Uranus | 2.4° prograde | n/a | n/a | n/a | n/a | n/a | n/a |
| Venus → Neptune | 60.1° | 299.9° | **0.0074** | **0.0087** | 144.1 | 130.9 | 275.0 |
| Earth → Saturn | 26.1° | 333.9° | **0.0108** | **0.0304** | 60.1 | 39.2 | 99.3 |
| Earth → Neptune | 46.9° | 313.1° | **0.0044** | **0.0401** | 140.6 | 132.0 | 272.6 |
| Mars → Earth | 19.6° | 340.4° | 0.1996 | 0.2000 | 19.4 | 29.3 | 48.7 |
| Mars → Saturn | 80.8° | 279.2° | 0.1164 | 0.1184 | 54.3 | 42.2 | 96.6 |
| Mars → Uranus | 39.3° | 320.7° | **0.0067** | 0.0644 | 97.9 | 88.2 | 186.1 |
| Mars → Neptune | 101.7° | 258.3° | **0.0269** | **0.0280** | 141.7 | 134.8 | 276.5 |
| Saturn → Neptune | 7.2° | 352.8° | **0.0001** | **0.0259** | 168.7 | 168.8 | 337.5 |
| Uranus → Saturn | 36.9° | 323.1° | **0.0032** | 0.0565 | 120.1 | 123.4 | 243.5 |
| Uranus → Neptune | 57.8° | 302.2° | **0.0028** | 0.0803 | 209.7 | 212.5 | 422.2 |
| Neptune → Venus | 16.5° | 343.5° | **0.0005** | **0.0095** | 134.1 | 143.7 | 277.8 |

**Bold** is below the 0.05 AU floor. Venus → Uranus has a prograde short arc at
400 d, so the long way does not apply: the branch is refusal-gated and the short
way is already the geometry.

**The gate.** The plan gives the branch two floors and the prototype applies
both:

* the **conic perihelion** — the immediate screen before a candidate is built —
  is below 0.05 AU on **13 of the 18 routes**;
* the **arc's own minimum distance**, which is what `PlanArc` would measure, is
  below 0.05 AU on **9 of the 17 measured arcs**. A long-way conic can pass
  inside the floor at a perihelion the swept segment never reaches —
  Mercury → Uranus dips to 0.0056 AU but the arc turns at 0.0309 — so the two
  counts differ.

Both are a majority, so the stop condition holds. The margin on the arc column
is **one arc**: 9 of 17 is a bare majority, and the note records it rather than
rounding it up. The perihelion screen, which the plan says to apply first,
rejects nearly three quarters.

**Why it is this bad.** A long-way arc sweeps more than π, so it runs in from
the departure radius to a perihelion inside both planets' orbits and back out to
the target. The near-360° sweeps are the worst: Saturn → Neptune's 352.8° arc
reaches **0.0001 AU**, a few solar radii, and Neptune → Venus's 343.5° reaches
0.0005. Nothing in the route class separates the survivors: the eight that clear
are Mercury → Venus (120° short), Mercury → Saturn (80°), Venus → Saturn (39°),
Mars → Earth (20°), Mars → Saturn (81°), Mars → Uranus (39°), Uranus → Saturn
(37°) and Uranus → Neptune (58°), which is not a family.

**It is not a candidate worth building either.** The cheapest clearing arc is
**37.4 km/s** and the rest are **48.7–422.2 km/s** before the break and the
capture are added, for a 400-day trip. Every route that still refuses after
Phase 2 already has a next-short-way window — 1,276 d at the nearest, Earth →
Saturn 2030-05-14 — and the short-way plans recorded at these windows cost
**47–981 km/s**, not 300-plus for a solar-grazing arc. Of the 13 routes still
refused, the conic perihelion screen rejects **11** and the arc minimum rejects
**7**.

**The sample is generous, not harsh.** The floor search climbs from a short
seed, so the durations it probes are shorter than 400 d, and the clearance gets
worse as the trip shortens:

| Trip time | Arcs measured | Perihelion below 0.05 AU | Arc minimum below 0.05 AU |
|---|---:|---:|---:|
| 200 d | 14 | 13 | 12 |
| 400 d | 17 | 13 | 9 |
| 800 d | 14 | 9 | 4 |
| 1,200 d | 13 | 8 | 1 |

At 200 d, which is closer to where a floor search actually looks, **12 of 14**
arcs pass inside the floor. The 400 d sample the plan chose flatters the branch.

**What this settles.** The 0.05 AU floor is the right rule and it is the reason
the branch does not ship. No `MinimumSolarClearanceM` constant was added,
`PlanArc` does not measure a minimum solar distance, and `TrajectoryPlan`
`IsFeasible` still checks only the thrust limit. The measurement, not a missing
gate, is the answer: `SolveLongWay` is not in `LambertSolver`. The branch stays a
research entry point; a future attempt needs a different geometry than
"the same two points the other way round" — a powered or multi-revolution
option, or a departure window that puts the perihelion outside the floor — and
must start by re-measuring this table.

**Verification.** No production file changed in this step, but the branch's
Phase 0–2 code is in the diff against `main`, so `tools/check.sh --changed` ran
the branch's `flight, deep, presentation, smoke` EditMode categories over the
full tree: **574 tests, 0 failed, 0 skipped in 968 s**, and the OKF bundle
reported 58 concepts, 0 warnings and 0 errors. `tools/dotnet-bench.sh --matrix
--runs 1` is unchanged at **36 plots / 20 refusals** (13 at 0.3 g and 23 at the
1 g retry), which is the proof that no plan moved.

## Route candidates: the per-candidate cache (2026-11-28)

Phase 5a of [the route-options plan](/production/route-options-plan.md) gave the
session a **route list** — fastest, cheapest, next window — and the plot still
solves only the fastest row it already had. Two things in this note's subject
changed, and neither is a phase:

* **The cache key carries the candidate's geometry.** The preview window, the
  retimed plan and the pin seed are now keyed by the coast branch and the
  second-burn sense beside the departure date, target, burn level and arrival
  style. Every shipped row is short way and braking, so the default path looks
  up the keys it always did; the added fields are what stop a long-way or
  accelerating plan — or its pin seed, which is the basin a build starts in —
  from ever seeding a short-way one.
* **The cheapest row is one build, on selection.** Selecting it runs one
  certified `PlanAtDuration` at the window's slow end on the background worker,
  the same call the `retime max` phase times. The plot builds no cheapest plan:
  `RouteBuilds` stays at zero until a player selects the row, so the plot's own
  cost is the route it already solved and the row it already drew.

The prefetch is armed from the selected row — its departure, burn level,
arrival style, window and geometry — and still never publishes. The 64-slot
retime bound and the 8-window bound are unchanged.

**The route matrix did not move.** `tools/dotnet-bench.sh --matrix --runs 1` is
**39 plots / 17 refusals**, and every cell's level, floor, window, delta-v,
refusal class, next-window date and build counts are identical to the Phase 4b
record: the geometry key changes which dictionary a plan is found in, not which
plan is built.

### The six-route benchmark

The committed baseline (`2026-11-27`) predates three changes on `main`: Phase 2's
geometry scan (Mars → Earth is recorded as a **refusal** at 722 ms and now plots
in 5.8 s), ADR-026's reverse-route window probe (Venus → Earth 38.6 s and Uranus
→ Earth 36.6 s are pre-fix), and the start-trip drag policy (its drag starts at
the window minimum, not the start step). Its deltas are therefore not this
step's. The controlled comparison is the **same tree either side of the
change** — `main`'s tip `9af9e2e` and this branch — on the warm test project,
median of three, M4 Max, Unity 7000.0.0a22, 2026-11-28:

| Route | Plot | Retime mid | Retime max | Drag median / worst | Begin | Begin @max |
|---|---|---|---|---|---|---|
| Earth → Mars | 3,175 → **3,133** (−1.3%) | 297 → **294** (−0.9%) | 297 → **293** (−1.1%) | 0 / 260 → 0 / **259** | 3,125 → **3,110** (−0.5%) | 0 → 0 |
| Earth → Venus | 2,813 → **2,790** (−0.8%) | 355 → **352** (−0.8%) | 296 → **283** (−4.0%) | 0 / 264 → 0 / **261** | 3,415 → **3,339** (−2.2%) | 0 → 0 |
| Earth → Uranus | 4,897 → **4,787** (−2.2%) | 332 → **321** (−3.4%) | 384 → **373** (−2.9%) | 0 / 260 → 0 / **254** | 0 → **0** | 0 → **0** |
| Mars → Earth | 6,015 → **5,849** (−2.8%) | 348 → **336** (−3.4%) | 413 → **403** (−2.4%) | — | 4,728 → **4,553** (−3.7%) | 12 → **1** |
| Venus → Earth | 8,416 → **7,937** (−5.7%) | 5,144 → **4,889** (−5.0%) | 477 → **454** (−4.8%) | — | 5,152 → **4,908** (−4.7%) | 6 → 20 |
| Uranus → Earth | 8,050 → **7,497** (−6.9%) | 429 → **394** (−8.1%) | 392 → **373** (−4.8%) | — | 4,395 → **4,041** (−8.1%) | 7 → 128 |

Every phase fell, by 0.5–8%, and none rose; the uniform direction is drift between
the two runs rather than the code, whose only added plot work is a three-row
list. Against the **committed** baseline the three Earth plots — the phases this
step has to protect — are **0.0%, +0.9% and +0.8%**, and the drags are unchanged
in behaviour: **0 ms median, 254–261 ms worst, 0 built, 8 from the cache, 2
prefetched**, the same counts in both runs.

The instrument flags phases at or above 25%, and against the stale baseline it
flags five: **Mars → Earth / plot +710.2%** (a refusal becoming a plot, Phase
2), **Venus → Earth / plot −79.5%** and **Uranus → Earth / plot −79.5%**
(ADR-026), and **Venus → Earth / begin-retime +300.5%** with **Uranus → Earth /
begin-retime +499.4%**. The last two are differences between two Begin medians
of about five seconds — **5.6 → 19.5 ms** and **7.0 → 128.0 ms** — so they are
0.1–3% of the phase they are subtracted from, not a cost that was added. The
baseline is worth re-recording on a quiet machine; this step did not re-record
it, so the stale cells stay visible.

## The spiral departure (2026-11-29)

Phase 1 of [the spiral departure plan](/production/spiral-route-plan.md) replaced
the burn-to-ceiling climb on the `Thrust` refusal path with a **prograde spiral
departure**: burn at the plan's level until the specific energy relative to the
departure body reaches the split's `v∞²/2`, then coast a two-body conic to the
`1.02 × SOI` handover. The model is in [the spiral
departure](/simulation/spiral-departure.md); the superseded climb is [the
powered climb](/simulation/powered-climb.md).

**The stop is an energy, not a radius.** At Jupiter, 1 g, `v∞ = 16 km/s`, the
burn is **1,966.2 s (0.55 h) / 19.1 km/s** and ends at about **93,300 km**, with
a **34.06 d** conic coast to the 49,169,399 km ceiling. At 0.3 g the same stop is
**7,393.8 s (2.05 h) / 21.8 km/s**, ending near 182,000 km. The local gravity at
the 1 g stop is still about 14.5 m/s², above the 9.7 m/s² drive: `v²/r` lifts the
ship, the drive never out-thrusts gravity. Escape energy (`v∞ = 0`) is
**0.48 h / 16.7 km/s** and the coast is the long near-parabolic one, so a 200-day
route uses a positive `v∞`.

**Probe, `Jupiter → Earth` 200 d.**

| Level | Before (burn-to-ceiling climb) | After (spiral) |
|---|---:|---:|
| 1 g | 1,936,522.2 m/s, 8 arcs, climb 98,986.4 s to the ceiling | **95,853.6 m/s, 9 arcs**, spiral 1,966.2 s / 19.1 km/s, coast 34.06 d |
| 0.3 g | refused `Thrust` | **104,125.6 m/s, 9 arcs**, spiral 7,393.8 s / 21.8 km/s, coast 34.05 d |

The 1 g departure (the `Climb` burn) is **19.1 km/s**, not the old climb's
~960 km/s. The plan peaks at the commanded level and closes the usual 1 km /
1 m/s chain.

**The matrix.** `tools/dotnet-bench.sh --matrix --runs 1` goes from **39 plots /
17 refusals** to **40 / 16**, but the rows move. The Jupiter row:

| Cell | Before | After |
|---|---|---|
| Jupiter → Mercury | 7.70427 d / 3,432,977.7 m/s at 1 g | **47.41733 d / 1,998,843.9 m/s at 0.3 g** |
| Jupiter → Venus | 45.52876 d / 1,994,305.3 m/s at 1 g | **24.46555 d / 2,819,626.0 m/s at 0.3 g** |
| Jupiter → Earth | 85.47083 d / 1,978,828.8 m/s at 1 g | **24.67357 d / 2,872,478.5 m/s at 0.3 g** |
| Jupiter → Mars | refused on trip time | **62.11638 d / 452,153.4 m/s at 0.3 g** |

The three old 1 g cells now publish at **0.3 g**, the level at which the spiral
first plots; their floors are the full-blast crossings. The trade is **not a
uniform win**: Mercury's minimum is slower but cheaper (7.70 d/3,433 km/s →
47.42 d/1,999 km/s), Venus is faster and costs **825.3 km/s** more (45.53/1,994 →
24.47/2,820, +41%), and Earth is much faster and costs **893.6 km/s** more
(85.47/1,979 → 24.67/2,872, +45%) — about **0.8–0.9 Mm/s** each. At the old
85.47 d time the spiral plan is **285.9 km/s** against **1,978.8 km/s**.
Jupiter → Mars is the one other Jupiter cell that flips, and it is recorded, not
hidden.

The refusal classes also moved. Jupiter → Saturn and Uranus changed from
`ShortWayGeometry` at both levels to **`TimeBudget`** at both: the spiral's
**167.55883 d** is now the binding term — "the spiral departure needs 167.55883 d
… and the trip leaves 122.19534 d" at Saturn — and both lost the next-window
date they used to report. Neptune keeps `ShortWayGeometry`. The departure is now
the stated blocker for Saturn and Uranus, not a short-way geometry.

**The 23 non-Jupiter cells.** Removing the 1 g gate also moves the 0.3 g attempts
on the **Venus, Saturn, Uranus and Neptune** rows. Those cells used to refuse at
0.3 g with `Thrust` and plot on the 1 g retry; the spiral now flies at 0.3 g, so
the matrix publishes the lower-level plan. **23 cells** move: Venus 5, Saturn 6,
Uranus 5, Neptune 7. The change is not uniform: the new 0.3 g floors span
**3.50 d** (Venus → Earth) to **947.53 d** (Venus → Uranus), and the examples run
from **Saturn → Uranus 69.65656 → 35.81598 d (−49%)** to **Neptune → Jupiter
30.60371 → 54.45875 d (+78%)**:

| Cell | 1 g retry (before) | 0.3 g spiral (after) |
|---|---:|---:|
| Venus → Mercury | 2.56155 d | **4.05239 d** |
| Uranus → Jupiter | 20.89908 d | **37.09614 d** |
| Neptune → Jupiter | 30.60371 d | **54.45875 d** |
| Saturn → Uranus | 69.65657 d | **35.81598 d** |

The 1 g plans the retry used are still available and **unchanged**; only the
published 0.3 g attempt moved. This is the deliberate cost of the front-loaded
no-gate decision: the plan's "no 1 g gate" and "every cell outside the Jupiter
row is unchanged" cannot both hold, and the no-gate decision wins. A later gate
can restore the old rows.

**The floor search.** A refused coast floor on a body whose local gravity
exceeds the drive is retried once with the measured spiral climb (34 d) added to
the seed, and the feasible retry is returned; a body whose first search plots
never pays it, so a plan that already works keeps its floor. If the retry is also
infeasible, the first refusal is returned.

**Cost.** The Jupiter cells' plot times are 1.6–2.1 s, in line with the other
Jupiter row cells. No matrix route outside the Jupiter row takes the spiral **at
the level it used to publish**; the 23 cells take it at 0.3 g, where they used to
refuse. The six-route benchmark has no Jupiter departure, so it is unchanged.

## The powered-route table (2026-11-29)

The acceptance evidence for [the spiral
departure](/simulation/spiral-departure.md) and [the powered
route](/simulation/powered-route.md): all eight major planets, every ordered
pair except self — 56 pairs at 0.3 g and 1.0 g, **112 rows**. The instrument is
`tools/dotnet-bench.sh --powered` on plain .NET 10 Release, and it writes
`build/powered-comparison-final.json` and `.md`; this copy is the committed
record. The departure state is the matrix's — Gateway for Earth, the conic
parking orbit for every other planet — at JD 2461359.5 with conic capture.

**Columns and verdicts.** *Today* is `TripPlanner.PlanFastest` at the row's
level: the nav computer's minimum — not the start trip the plot opens at
(Jupiter → Earth at 0.3 g opens at 52.76 d, not 24.67) — and also the
production **Sprint** row's plan. *Spiral + coast* is Today's own plan
(`source: shipped`) when Today already flies a `FlightPhase.Climb` arc, and
otherwise the ideal bang-coast-bang at Today's total time (`source: ideal`):
`tau = (aT - sqrt(a²T² - 4aD)) / (2a)` and `dv = 2a*tau` over the straight-line
distance `D`. *Sprint* is always the ideal zero-coast floor, `2 sqrt(D/a)` days
and `2 sqrt(aD)` m/s. The ideal columns ignore the departure and arrival wells
and carry no capture; they are floors, not routes. `keep today` means the ideal
spiral + coast spends at least 90% of Today's delta-v, so there is no delta-v
headroom at Today's time; the Sprint column carries the faster floor — it
ignores both wells, so it can also be cheaper; it is not a route.
A shipped cell is `keep today` by construction, because it is Today's own plan.
`coast wins` means it spends less than 90%; `refused` means Today refused and
its class stands; `sprint only` means Today refused but the ideal sprint beats
the duration the refusal names (`RefusalInfo.AvailableSeconds`) — a floor, not
an offered row. A `coast wins` cell is an ideal to investigate, not a claim that
a plan flies.

| Route | Level | Today (d / km/s) | Spiral + coast (d / km/s) | Sprint (d / km/s) | Source | Refusal | Verdict |
|---|---:|---:|---:|---:|---|---|---|
| Mercury → Venus | 0.3 g | 72.46 / 78 | 72.46 / 25 | 3.79 / 964 | ideal | — | coast wins |
| Mercury → Venus | 1 g | 62.20 / 84 | 62.20 / 29 | 2.08 / 1761 | ideal | — | coast wins |
| Mercury → Earth | 0.3 g | 83.00 / 102 | 83.00 / 35 | 4.80 / 1220 | ideal | — | coast wins |
| Mercury → Earth | 1 g | 74.55 / 105 | 74.55 / 39 | 2.63 / 2227 | ideal | — | coast wins |
| Mercury → Mars | 0.3 g | 6.41 / 1567 | 6.41 / 1019 | 5.94 / 1510 | ideal | — | coast wins |
| Mercury → Mars | 1 g | 3.48 / 2788 | 3.48 / 1909 | 3.25 / 2757 | ideal | — | coast wins |
| Mercury → Jupiter | 0.3 g | 12.77 / 2073 | 12.77 / 1960 | 11.73 / 2980 | ideal | — | keep today |
| Mercury → Jupiter | 1 g | 7.57 / 3225 | 7.57 / 3022 | 6.42 / 5442 | ideal | — | keep today |
| Mercury → Saturn | 0.3 g | — | — | 16.05 / 4079 | — | ShortWayGeometry | refused |
| Mercury → Saturn | 1 g | — | — | 8.79 / 7447 | — | ShortWayGeometry | refused |
| Mercury → Uranus | 0.3 g | — | — | 22.87 / 5814 | — | ShortWayGeometry | refused |
| Mercury → Uranus | 1 g | — | — | 12.53 / 10615 | — | ShortWayGeometry | refused |
| Mercury → Neptune | 0.3 g | — | — | 28.57 / 7261 | — | ShortWayGeometry | refused |
| Mercury → Neptune | 1 g | — | — | 15.65 / 13258 | — | ShortWayGeometry | refused |
| Venus → Mercury | 0.3 g | 4.05 / 1000 | 4.05 / 1000 | 3.79 / 964 | shipped | — | keep today |
| Venus → Mercury | 1 g | 2.56 / 1847 | 2.56 / 902 | 2.08 / 1761 | ideal | — | coast wins |
| Venus → Earth | 0.3 g | 3.50 / 840 | 3.50 / 840 | 3.00 / 763 | shipped | — | keep today |
| Venus → Earth | 1 g | 2.05 / 1460 | 2.05 / 699 | 1.64 / 1393 | ideal | — | coast wins |
| Venus → Mars | 0.3 g | 5.85 / 1454 | 5.85 / 1454 | 5.65 / 1437 | shipped | — | keep today |
| Venus → Mars | 1 g | 3.55 / 2713 | 3.55 / 1540 | 3.10 / 2623 | ideal | — | coast wins |
| Venus → Jupiter | 0.3 g | 12.00 / 2998 | 12.00 / 2998 | 11.80 / 2999 | shipped | — | keep today |
| Venus → Jupiter | 1 g | 7.96 / 3287 | 7.96 / 2804 | 6.46 / 5476 | ideal | — | coast wins |
| Venus → Saturn | 0.3 g | — | — | 15.66 / 3982 | — | ShortWayGeometry | refused |
| Venus → Saturn | 1 g | — | — | 8.58 / 7270 | — | ShortWayGeometry | refused |
| Venus → Uranus | 0.3 g | 947.53 / 111 | 947.53 / 111 | 22.58 / 5739 | shipped | — | keep today |
| Venus → Uranus | 1 g | 692.36 / 135 | 692.36 / 94 | 12.37 / 10477 | ideal | — | coast wins |
| Venus → Neptune | 0.3 g | — | — | 28.38 / 7213 | — | ShortWayGeometry | refused |
| Venus → Neptune | 1 g | — | — | 15.54 / 13168 | — | ShortWayGeometry | refused |
| Earth → Mercury | 0.3 g | 5.93 / 1352 | 5.93 / 624 | 4.80 / 1221 | ideal | — | coast wins |
| Earth → Mercury | 1 g | 3.23 / 2408 | 3.23 / 1151 | 2.63 / 2230 | ideal | — | coast wins |
| Earth → Venus | 0.3 g | 3.93 / 842 | 3.93 / 356 | 3.01 / 765 | ideal | — | coast wins |
| Earth → Venus | 1 g | 2.18 / 1523 | 2.18 / 639 | 1.65 / 1397 | ideal | — | coast wins |
| Earth → Mars | 0.3 g | 6.67 / 1538 | 6.67 / 951 | 5.99 / 1523 | ideal | — | coast wins |
| Earth → Mars | 1 g | 3.72 / 2813 | 3.72 / 1669 | 3.28 / 2781 | ideal | — | coast wins |
| Earth → Jupiter | 0.3 g | 12.71 / 3054 | 12.71 / 2164 | 12.00 / 3050 | ideal | — | coast wins |
| Earth → Jupiter | 1 g | 7.07 / 5571 | 7.07 / 3781 | 6.57 / 5568 | ideal | — | coast wins |
| Earth → Saturn | 0.3 g | — | — | 15.38 / 3910 | — | ShortWayGeometry | refused |
| Earth → Saturn | 1 g | — | — | 8.43 / 7138 | — | ShortWayGeometry | refused |
| Earth → Uranus | 0.3 g | 32.15 / 2432 | 32.15 / 2316 | 22.43 / 5700 | ideal | — | keep today |
| Earth → Uranus | 1 g | 27.24 / 2582 | 27.24 / 2480 | 12.28 / 10407 | ideal | — | keep today |
| Earth → Neptune | 0.3 g | — | — | 28.23 / 7175 | — | ShortWayGeometry | refused |
| Earth → Neptune | 1 g | — | — | 15.46 / 13099 | — | ShortWayGeometry | refused |
| Mars → Mercury | 0.3 g | 6.67 / 1548 | 6.67 / 924 | 5.94 / 1510 | ideal | — | coast wins |
| Mars → Mercury | 1 g | 3.63 / 2788 | 3.63 / 1715 | 3.25 / 2757 | ideal | — | coast wins |
| Mars → Venus | 0.3 g | 6.24 / 1458 | 6.24 / 916 | 5.65 / 1437 | ideal | — | coast wins |
| Mars → Venus | 1 g | 3.45 / 2633 | 3.45 / 1633 | 3.10 / 2623 | ideal | — | coast wins |
| Mars → Earth | 0.3 g | 6.59 / 1548 | 6.59 / 976 | 5.99 / 1522 | ideal | — | coast wins |
| Mars → Earth | 1 g | 3.65 / 2814 | 3.65 / 1736 | 3.28 / 2779 | ideal | — | coast wins |
| Mars → Jupiter | 0.3 g | 11.08 / 2674 | 11.08 / 1843 | 10.40 / 2642 | ideal | — | coast wins |
| Mars → Jupiter | 1 g | 6.19 / 4895 | 6.19 / 3193 | 5.69 / 4824 | ideal | — | coast wins |
| Mars → Saturn | 0.3 g | — | — | 16.25 / 4129 | — | ShortWayGeometry | refused |
| Mars → Saturn | 1 g | — | — | 8.90 / 7539 | — | ShortWayGeometry | refused |
| Mars → Uranus | 0.3 g | — | — | 22.33 / 5676 | — | ShortWayGeometry | refused |
| Mars → Uranus | 1 g | — | — | 12.23 / 10364 | — | ShortWayGeometry | refused |
| Mars → Neptune | 0.3 g | — | — | 28.74 / 7305 | — | ShortWayGeometry | refused |
| Mars → Neptune | 1 g | — | — | 15.74 / 13337 | — | ShortWayGeometry | refused |
| Jupiter → Mercury | 0.3 g | 47.42 / 1999 | 47.42 / 1999 | 11.73 / 2981 | shipped | — | keep today |
| Jupiter → Mercury | 1 g | 41.89 / 3031 | 41.89 / 3031 | 6.42 / 5442 | shipped | — | keep today |
| Jupiter → Venus | 0.3 g | 24.47 / 2820 | 24.47 / 2820 | 11.80 / 2999 | shipped | — | keep today |
| Jupiter → Venus | 1 g | 45.56 / 1408 | 45.56 / 1408 | 6.46 / 5476 | shipped | — | keep today |
| Jupiter → Earth | 0.3 g | 24.67 / 2872 | 24.67 / 2872 | 12.00 / 3049 | shipped | — | keep today |
| Jupiter → Earth | 1 g | 84.74 / 290 | 84.74 / 290 | 6.57 / 5567 | shipped | — | keep today |
| Jupiter → Mars | 0.3 g | 62.12 / 452 | 62.12 / 452 | 10.40 / 2643 | shipped | — | keep today |
| Jupiter → Mars | 1 g | 69.04 / 346 | 69.04 / 346 | 5.69 / 4825 | shipped | — | keep today |
| Jupiter → Saturn | 0.3 g | — | — | 18.87 / 4796 | — | TimeBudget | sprint only |
| Jupiter → Saturn | 1 g | — | — | 10.33 / 8755 | — | TimeBudget | sprint only |
| Jupiter → Uranus | 0.3 g | — | — | 22.42 / 5699 | — | TimeBudget | sprint only |
| Jupiter → Uranus | 1 g | — | — | 12.28 / 10405 | — | TimeBudget | sprint only |
| Jupiter → Neptune | 0.3 g | — | — | 30.28 / 7698 | — | ShortWayGeometry | refused |
| Jupiter → Neptune | 1 g | — | — | 16.59 / 14054 | — | ShortWayGeometry | refused |
| Saturn → Mercury | 0.3 g | 73.60 / 935 | 73.60 / 935 | 16.05 / 4079 | shipped | — | keep today |
| Saturn → Mercury | 1 g | 72.52 / 989 | 72.52 / 453 | 8.79 / 7447 | ideal | — | coast wins |
| Saturn → Venus | 0.3 g | 57.60 / 2557 | 57.60 / 2557 | 15.66 / 3982 | shipped | — | keep today |
| Saturn → Venus | 1 g | 51.63 / 3477 | 51.63 / 608 | 8.58 / 7270 | ideal | — | coast wins |
| Saturn → Earth | 0.3 g | 57.12 / 2498 | 57.12 / 2498 | 15.38 / 3910 | shipped | — | keep today |
| Saturn → Earth | 1 g | 51.41 / 3366 | 51.41 / 589 | 8.43 / 7139 | ideal | — | coast wins |
| Saturn → Mars | 0.3 g | 58.64 / 2391 | 58.64 / 2391 | 16.25 / 4130 | shipped | — | keep today |
| Saturn → Mars | 1 g | 52.46 / 3302 | 52.46 / 644 | 8.90 / 7539 | ideal | — | coast wins |
| Saturn → Jupiter | 0.3 g | 33.92 / 4733 | 33.92 / 4733 | 18.87 / 4796 | shipped | — | keep today |
| Saturn → Jupiter | 1 g | 19.15 / 8774 | 19.15 / 2564 | 10.33 / 8755 | ideal | — | coast wins |
| Saturn → Uranus | 0.3 g | 35.82 / 5219 | 35.82 / 5219 | 20.43 / 5194 | shipped | — | keep today |
| Saturn → Uranus | 1 g | 69.66 / 1913 | 69.66 / 767 | 11.19 / 9482 | ideal | — | coast wins |
| Saturn → Neptune | 0.3 g | — | — | 23.72 / 6029 | — | TimeBudget | sprint only |
| Saturn → Neptune | 1 g | — | — | 12.99 / 11007 | — | ShortWayGeometry | refused |
| Uranus → Mercury | 0.3 g | 82.91 / 1589 | 82.91 / 1589 | 22.87 / 5814 | shipped | — | keep today |
| Uranus → Mercury | 1 g | 81.55 / 1604 | 81.55 / 820 | 12.53 / 10615 | ideal | — | coast wins |
| Uranus → Venus | 0.3 g | 71.34 / 2353 | 71.34 / 2353 | 22.58 / 5739 | shipped | — | keep today |
| Uranus → Venus | 1 g | 64.74 / 2741 | 64.74 / 1010 | 12.37 / 10477 | ideal | — | coast wins |
| Uranus → Earth | 0.3 g | 72.42 / 2152 | 72.42 / 2152 | 22.43 / 5700 | shipped | — | keep today |
| Uranus → Earth | 1 g | 63.07 / 2835 | 63.07 / 1023 | 12.28 / 10407 | ideal | — | coast wins |
| Uranus → Mars | 0.3 g | 72.83 / 2139 | 72.83 / 2139 | 22.33 / 5676 | shipped | — | keep today |
| Uranus → Mars | 1 g | 69.43 / 2232 | 69.43 / 920 | 12.23 / 10364 | ideal | — | coast wins |
| Uranus → Jupiter | 0.3 g | 37.10 / 5731 | 37.10 / 5731 | 22.42 / 5699 | shipped | — | keep today |
| Uranus → Jupiter | 1 g | 20.90 / 10628 | 20.90 / 3380 | 12.28 / 10405 | ideal | — | coast wins |
| Uranus → Saturn | 0.3 g | — | — | 20.43 / 5194 | — | TimeBudget | sprint only |
| Uranus → Saturn | 1 g | — | — | 11.19 / 9482 | — | ShortWayGeometry | refused |
| Uranus → Neptune | 0.3 g | — | — | 26.79 / 6811 | — | TimeBudget | sprint only |
| Uranus → Neptune | 1 g | — | — | 14.68 / 12434 | — | ShortWayGeometry | refused |
| Neptune → Mercury | 0.3 g | 247.07 / 554 | 247.07 / 554 | 28.57 / 7261 | shipped | — | keep today |
| Neptune → Mercury | 1 g | 159.04 / 1138 | 159.04 / 654 | 15.65 / 13258 | ideal | — | coast wins |
| Neptune → Venus | 0.3 g | 187.01 / 817 | 187.01 / 817 | 28.38 / 7213 | shipped | — | keep today |
| Neptune → Venus | 1 g | 185.81 / 981 | 185.81 / 552 | 15.54 / 13168 | ideal | — | coast wins |
| Neptune → Earth | 0.3 g | 109.45 / 2566 | 109.45 / 2566 | 28.23 / 7175 | shipped | — | keep today |
| Neptune → Earth | 1 g | 113.01 / 2290 | 113.01 / 900 | 15.46 / 13100 | ideal | — | coast wins |
| Neptune → Mars | 0.3 g | 112.96 / 2390 | 112.96 / 2390 | 28.74 / 7305 | shipped | — | keep today |
| Neptune → Mars | 1 g | 98.50 / 3386 | 98.50 / 1073 | 15.74 / 13337 | ideal | — | coast wins |
| Neptune → Jupiter | 0.3 g | 54.46 / 7657 | 54.46 / 7657 | 30.28 / 7698 | shipped | — | keep today |
| Neptune → Jupiter | 1 g | 30.60 / 14286 | 30.60 / 4139 | 16.59 / 14054 | ideal | — | coast wins |
| Neptune → Saturn | 0.3 g | 47.80 / 5958 | 47.80 / 5958 | 23.72 / 6029 | shipped | — | keep today |
| Neptune → Saturn | 1 g | 27.01 / 11258 | 27.01 / 2821 | 12.99 / 11007 | ideal | — | coast wins |
| Neptune → Uranus | 0.3 g | 125.70 / 1532 | 125.70 / 1532 | 26.79 / 6811 | shipped | — | keep today |
| Neptune → Uranus | 1 g | 129.17 / 1457 | 129.17 / 709 | 14.68 / 12434 | ideal | — | coast wins |

**What it says.** Of the 112 rows, **80 plot today and 32 refuse**; the verdicts
are **45 `coast wins`, 35 `keep today`, 25 `refused` and 7 `sprint only`**. The
spiral + coast cell is **shipped on 31 rows** — every plotted Jupiter row at
both levels (Mercury, Venus, Earth and Mars), plus the 0.3 g departures from
Venus, Saturn, Uranus and Neptune, where the spiral is the plan Today already
flies — and **ideal on 49**.

The **inner routes already sit near the sprint floor**. Gateway → Mars at 0.3 g
is **6.67 d** against a **5.99 d** floor, 11% above it; Gateway → Venus is
**3.93 d** against **3.01 d**, 31% above. The ideal coast at the same time still
shows real headroom in delta-v — **951 km/s** against today's 1,538 on Mars, and
**356** against 842 on Venus — which is what `coast wins` records. The floor is
cheap to reach only because the routes are short; the powered family cannot
compress the time much further.

The **outer routes are dominated by the departure well**. Mercury → Earth at
0.3 g plots at **83.00 d / 102 km/s** against a **4.80 d / 1,220 km/s** floor,
17× slower; the ideal coast at 83 d spends **35 km/s**, a third of today's.
Venus → Uranus at 0.3 g is **947.53 d / 111 km/s** against a **22.58 d / 5,739
km/s** floor, 42× slower, and at 1 g it is **692.36 d / 135 km/s** against
**12.37 d / 10,477 km/s**, 56× — the widest gap in the table. Neptune → Venus is
**187.01 d / 817 km/s** against **28.38 d / 7,213 km/s**. Across the plotted rows
the time ratio to the floor runs from **1.02×** (Venus → Jupiter at 0.3 g,
already at it) to **56×** (Venus → Uranus at 1 g): the departure and capture
ends, not the heliocentric middle, set the bill.

The **23-cell re-baseline** is visible as the shipped 0.3 g rows. Removing the
1 g gate let the spiral fly the **Venus (5), Saturn (6), Uranus (5) and Neptune
(7)** 0.3 g attempts that used to refuse `Thrust` and plot on the 1 g retry.
Their 1 g plans are unchanged, and their 1 g rows carry the ideal floor in the
Spiral + coast column.
The plan's "no 1 g gate" and "every cell outside the Jupiter row is unchanged"
cannot both hold; the no-gate decision wins, and the moved cells are recorded in
[the log](/log.md) and [ADR-031](/decisions/adr-031-spiral-and-powered-route.md).

The **refused cells** are **25 `ShortWayGeometry`** — the outer targets from
Mercury, Venus, Earth and Mars, Jupiter → Neptune, and the 1 g siblings of
Saturn → Neptune, Uranus → Saturn and Uranus → Neptune — and **7 `TimeBudget`**,
marked `sprint only`: Jupiter → Saturn and Jupiter → Uranus at both levels, and
Saturn → Neptune, Uranus → Saturn and Uranus → Neptune at 0.3 g. No row refuses
`Thrust` or `Approach` at the nav minimum; those classes appear at fixed
durations, such as the 200 d Jupiter → Earth powered build whose brake would
start inside Earth's handover ceiling. The 25 geometry refusals are out of
scope: the table reports them, and no code claims them.

**Instrument caveat.** This table is the .NET harness's. Its Gateway → Uranus at
0.3 g is **32.15 d / 2,432 km/s**, while the Editor certifies the coast floor at
**37.00540 d / 2,004.9 km/s**. Both are certified full-field plans and the
near-floor basin is a scatter; the **Editor's number ships**, and the .NET rows
are the repeatable instrument's record.

## The powered-seam probe (2026-11-29)

The matrix refuses **16 of 56 cells** after the spiral landed: **11 on
`ShortWayGeometry`** and **5 on `TimeBudget`**. The five `TimeBudget` cells are
a departure-size fault — the spiral needs 167.56 d at Jupiter, 367.51 d at
Saturn and 858.60 d at Uranus, more than the whole trip — and are a separate
problem. The eleven short-way cells are the question this probe answers: can the
**powered builder** claim them, since `PlanPowered` does not use a Lambert
transfer at all?

**The instrument.** `tools/dotnet-bench.sh --powered-seam` builds
`TripPlanner.PlanPowered` on the eleven cells at **1, 1.5, 2, 2.5, 3, 4, 6, 8
and 12×** the ideal zero-coast floor, `2 sqrt(D/a)`, at 0.3 g. A refused
crossing has no default trip time, so the floor is the only duration available
without inventing one. The probe is an instrument: it claims no cell and changes
no production code.

| Route | 1× | 1.5× | 2× | 2.5× | 3× | 4× | 6× | 8× | 12× |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Mercury → Saturn | — | — | — | — | — | — | — | — | — |
| Mercury → Uranus | — | — | — | — | — | — | — | — | — |
| Mercury → Neptune | — | — | — | — | — | — | — | — | — |
| Venus → Saturn | — | — | — | — | — | — | — | — | — |
| Venus → Neptune | — | — | — | — | — | — | — | — | — |
| Earth → Saturn | — | **1,649,546** | **1,932,959** | **1,245,144** | — | — | — | — | — |
| Earth → Neptune | — | — | — | — | — | — | — | — | — |
| Mars → Saturn | — | **1,709,509** | **1,192,608** | — | — | — | — | — | — |
| Mars → Uranus | — | — | — | — | — | — | — | — | — |
| Mars → Neptune | — | — | — | — | — | — | — | — | — |
| Jupiter → Neptune | — | — | — | — | — | — | — | — | — |

A cell is the delta-v in m/s of the feasible powered build; `—` is a refusal.

**Two of eleven close.** Earth → Saturn flies on **1.5–2.5×** (cheapest 1,245
km/s at 2.5×) and Mars → Saturn on **1.5–2×** (cheapest 1,193 km/s at 2×), so
if a refused crossing took the powered build the matrix would go from **40 plots
to 42**, not to 51. Both bands are narrow and bounded on the upper side: the
refusal changes to **`Approach`** at the next multiple — 3× for Earth → Saturn
and 2.5× for Mars → Saturn — because the brake starts inside the target's
handover ceiling (35,823,407 km against Saturn's 55,634,120 km at 3×). Longer
trips arrive slower and need less braking distance, so the brake starts closer
in.

**The other nine fail at the seed, not at the seam.** Every build, at every
multiple, returns `ShortWayGeometry` before the seam solve starts:
`BuildShortCoast` asks `PlanBurnOnlyMovingTarget` for a burn-only seed, and the
seed's brake does not close on the capture entry. The table is each cell's
**closest** approach across the nine samples, with the multiple it came from:

| Cell | Closest miss | At |
|---|---:|---:|
| Jupiter → Neptune | 1,450 m at 2.5 m/s | 2.5× |
| Mars → Uranus | 2,913 m at 0.4 m/s | 1× |
| Venus → Saturn | 3,410 m at 0.1 m/s | 4× |
| Mars → Neptune | 19,329 m at 3.1 m/s | 12× |
| Earth → Neptune | 23,135 m at 2.2 m/s | 12× |
| Venus → Neptune | 47,034 m at 1.9 m/s | 8× |
| Mercury → Saturn | 169,912 m at 4.5 m/s | 12× |
| Mercury → Uranus | 513,293 m at 20.6 m/s | 1× |
| Mercury → Neptune | 2,527,847 m at 150.8 m/s | 12× |

The seed solve is iterative and the exact metres move by a fraction of a percent
between runs; the JSON records each refused sample's seed sentence. The gate the
seed must clear is **1 km and 1 m/s**, so **Mars → Uranus and Venus → Saturn**
miss it only on position; Jupiter → Neptune and the rest also miss on velocity.
The first attempt, with the departure split's forced `v∞`, diverges by
10¹⁰–10¹² m; the fallback attempt converges to the numbers above.

**What it settles.** The powered route is not a free claim on the short-way
cells, and the wall is the **seed's convergence**, not the geometry, the trip
budget or the seam. `PlanPowered` replaces the seed's ray and brake direction
with the line of sight anyway; only its burn and brake durations are used. That
makes a 1 km / 1 m/s closure on the seed stricter than the caller needs. A
powered seed built to the accuracy the family actually uses — or a kinematic
seed from the requested duration when the burn-only solve refuses — is the next
thing to measure, and this probe is how to measure it.
