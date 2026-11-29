---
type: Design Document
title: The spiral departure out of a giant's well
description: The second departure model for a body whose gravity exceeds the drive — a prograde spiral burn to the departure split's specific energy, then a conic coast to the 1.02 x SOI handover, its selection, measured numbers, and limits.
tags: [simulation, navigation, departure, trajectory, propulsion, planning, spiral]
status: accepted
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-29T00:00:00Z }
---

# The model

A departure from a planet has two models. The shipped one is a **short quintic
break** onto the ship's own prograde tangent at the planetocentric escape speed,
followed by a **ballistic escape conic** to the departure handover ceiling
([the physical departure](/simulation/burn-coast-burn.md#the-physical-departure)).
It works everywhere the drive can hold the ship up. It cannot work at Jupiter:
the conic parking orbit sits at **80,400 km**, where the local gravity is
**19.6 m/s²** against a **9.7 m/s²** drive at 1 g, so no quintic break of any
duration brings its peak under the drive.

The **spiral departure** replaces the break and the escape conic with:

1. a prograde finite burn from the ship's parking state at the plan's level,
   integrated through the same summed field the departure burn uses;
2. a **two-body conic coast** from the burn's end state to the departure
   handover ceiling, `1.02 × SOI`;
3. the existing departure burn, coast, approach, brake, and capture chain, which
   start at the coast's ceiling state exactly as they do on the ballistic path.

The climb has two arcs: one `FiniteBurnArc` under `FlightPhase.Climb` and one
`ConicArc` under `FlightPhase.Escape`. The flight report calls the burn a
**Spiral departure**. The plan is still certified full-field, measured, and gated
by the same 1 km / 1 m/s chain.

# Why it works where the break cannot

A prograde spiral does not need the drive to cancel gravity. Raising the speed
raises the centrifugal term `v²/r`; once the speed is above circular the net
radial acceleration turns outward and the ship spirals out. The drive supplies
the speed change, and the planet's own rotation of the velocity does the lifting.
That is why one continuous burn can leave a well the break cannot break out of.

At the energy stop the local gravity is still above the drive. From Jupiter's
parking orbit at 1 g the burn ends at about **93,300 km**, where local gravity is
about **14.5 m/s²** — still above the 9.7 m/s² drive. The ship is not hovering or
out-thrusting gravity; it is moving fast enough sideways that the curved path
outruns the fall.

# The burn and the stop

The burn law is the profile's usual fixed-thrust arc: constant magnitude at the
commanded level, prograde along the velocity relative to the departure body. The
thrust direction is not a free attitude, so the only unknown is the **duration**.

The stop is an **energy**, not a radius. The burn ends when the specific energy
relative to the departure body reaches the departure split's `v∞`:

```text
0.5 v² − μ/r  ≥  0.5 v∞²
```

The energy rate while thrusting is `dE/dt = a × speed`, so a monotone correction
on that rate is the whole solve. The first duration at or above the target with
the smallest overshoot is accepted. A chosen `v∞` of zero would leave the coast
exactly parabolic, where the time to reach the ceiling diverges; the conic is
given a **100 m/s minimum excess**, which keeps it hyperbolic and costs nothing
measurable.

The conic is the two-body orbit of the burn's end state (`ConicElements.FromState`).
Its outbound true anomaly at the ceiling is `ν = acos((p/r_ceiling − 1)/e)`; the
coast is `TimeSincePeriapsis(ν_ceiling) − TimeSincePeriapsis(ν_start)`, and the
ceiling state comes from `StateAtTrueAnomaly`. The solve guards a hyperbolic
eccentricity, a `cos ν` inside [-1, 1], and a positive coast time.

The solved ceiling state is the departure burn's start, exactly as the escape
conic's ceiling state is on the ballistic path. The burn's end state is the
coast's start, so the chain closes structurally before the usual 1 km / 1 m/s
measurement.

# Measured at the epoch

JD 2461359.5, from Jupiter's conic parking orbit at 80,397.65 km, two-body burn
and conic for the stop, certified full-field for the reported plan. `v∞` is the
departure split's chosen 16 km/s on a 200-day `Jupiter → Earth` plan:

| Level | Burn | Δv | End radius | Coast to 1.02 × SOI | Plan total |
|---|---:|---:|---:|---:|---:|
| 1 g | **0.55 h** (1,966 s) | **19.1 km/s** | ~93,300 km | **34.1 d** | 95,853.6 m/s |
| 0.3 g | **2.05 h** (7,394 s) | **21.8 km/s** | ~182,000 km | **34.0 d** | 104,125.6 m/s |

The plan is nine arcs — spiral burn, conic coast, departure burn, heliocentric
coast, approach, brake, and the three-arc conic capture — and peaks at the
commanded level. The 0.3 g level is the same physics, not a special case: the
burn is longer and slower because the drive is weaker.

At escape energy (`v∞ = 0`) the 1 g burn is **0.48 h / 16.7 km/s**, and the coast
to the ceiling is the long near-parabolic one (about 150–230 d). A 200-day route
therefore cannot use it; the split chooses a positive `v∞` so the climb fits the
time left after the chain.

# Selection

The departure is a **choice**, not only a fallback. `TripPlanner.DepartureModel`
has three states, and the route list's two departure rows force the explicit
ones ([ADR-032](/decisions/adr-032-departure-choice.md)):

* **Auto** is the shipped rule and the default. The spiral is tried **only after
  the ballistic climb refuses for want of thrust**, and only when
  `GM / r² > a` — the measured condition that makes the break impossible. Every
  body the break can lift keeps the shipped departure unchanged; a station
  departure keeps the break because its hold orbit sits in a weak field.
* **Ballistic** never builds the spiral. The break's `Thrust` refusal stands, so
  a body the drive cannot lift reports that refusal instead of changing the
  departure.
* **Spiral** tries the spiral **first at every body**, whether or not the break
  could lift the ship. It bypasses the `GM / r² > a` test and does **not** fall
  back to the break: a spiral that cannot be built returns its own reason. The
  forced block is skipped when the departure-split search ranks candidates, so
  the split keeps its ballistic-then-spiral rule.

There is **no level gate**. The spiral runs at the plan's level, 0.3 g included.
At Auto's 0.3 g the criterion reaches more than Jupiter: the Venus, Saturn,
Uranus and Neptune wells whose breaks cannot hold 2.94 m/s² take the spiral, so
their 0.3 g matrix cells are re-baselined while their 1 g plans keep the
ballistic break. The 0.3 g and 1 g levels are different questions; the no-gate
decision answers both at the level the plan is built at.

A forced spiral is a real departure where the break also works — Mars at 0.3 g
from the conic parking radius, or Gateway, builds a plan with a `Climb` arc and
replaces the break. Measured at the epoch, the break's own minimum for
`Mars → Earth` at 0.3 g is **6.58733 d** and the forced spiral's is
**6.21264 d**; `Gateway → Mars` at 0.3 g is **6.66965 d** on the break and
**6.19739 d** on the spiral. At the break's trip time the forced spiral keeps
that time and flies the climb instead.

A forced spiral that cannot fit the time left after the chain refuses with the
spiral's own text, such as `the spiral departure needs 0.67208 d at the
2.942 m/s² level`, with `CoastRefusal.TimeBudget`. The route list keeps the
previous plan on screen, puts the refused plan and its class on the spiral row,
returns the highlight to the departure that is still drawn, and reverts the
model to the one that built that plan. A forced departure is a per-preview
override: a fresh plot resets the model to `Auto`, while a rebuild or a retime
keeps it.

The ballistic path stays in place beside it. `UseSpiralDeparture` is the test
seam that switches the spiral off to measure the ballistic refusal, and the
route list's ballistic row forces the same thing through `DepartureModel`.

# Where the split fits

The departure split chooses the `v∞` that minimises the plan's total delta-v.
For the spiral its rank-only cost is the burn's own spend, `acceleration ×
BreakSeconds`; the coast spends no thrust. The candidate is rejected when the
spiral's burn plus coast do not fit the time left after the capture chain and
the two fixed burns, so the split can choose a positive `v∞` for the long Jupiter
routes and cannot choose a zero one that the coast would never fit.

The split is held for the whole build, and the spiral cache is keyed by the
chosen `v∞` as well as the body, date, radius, ceiling, and level. A cached
spiral for one `v∞` is never read for another.

# Limits

* **One burn, fixed prograde.** The thrust stays along the instantaneous
  velocity for the whole climb. A steering law that turned the burn toward the
  transfer earlier would spend less; that is future work, not this model.
* **Not optimal control.** The stop is an energy, not a minimised cost. It is
  deterministic and cheap to solve, which is the trade.
* **One level, one burn.** A level change or a coast inside the well is not
  represented.
* **Refusal-gated under Auto.** Auto never runs the spiral on a successful
  ballistic build, so a plan the break already lifts cannot move; the forced
  `Spiral` model is the deliberate exception.

The old burn-to-ceiling climb is the historical record in [the powered
climb](/simulation/powered-climb.md). The measurement and the matrix are in
[Planning performance](/technical/planning-performance.md#the-spiral-departure-2026-11-29).
