---
type: Design Document
title: The powered climb out of a giant's well
description: The second departure model for a body whose gravity exceeds the drive — one prograde finite burn through the sphere of influence, its selection, endpoint, limits, and why the ballistic break cannot fly it.
tags: [simulation, navigation, departure, trajectory, propulsion, planning]
status: superseded
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T12:00:00Z }
---

> **Superseded on the refusal path by [ADR-031](/decisions/adr-031-spiral-and-powered-route.md)
> (2026-11-29).** The burn-to-ceiling powered
> climb no longer flies. A `Thrust` refusal now takes the [spiral
> departure](/simulation/spiral-departure.md): a prograde burn to the departure
> split's specific energy, then a conic coast to the `1.02 × SOI` handover. The
> 1 g gate is gone and the spiral runs at the plan's level. This page stays as
> the historical record of the climb that Phase 1 replaced; its measured
> numbers are the **After (powered climb)** column below.

# The model

A departure from a planet has two models. The shipped one is a **short quintic
break** onto the ship's own prograde tangent at the planetocentric escape speed,
followed by a **ballistic escape conic** to the departure handover ceiling
([the physical departure](/simulation/burn-coast-burn.md#the-physical-departure)).
It works everywhere the drive can hold the ship up. It cannot work at Jupiter:
the conic parking orbit sits at **80,400 km**, where the local gravity is
**19.6 m/s²** against a **9.7 m/s²** drive at 1 g, so no quintic break of any
duration brings its peak under the drive.

The **powered climb** replaced the break and the conic with one finite burn:

1. start at the ship's parking state — the planetocentric parking orbit, or the
   station's state where a station is the departure body;
2. thrust **prograde along the instantaneous velocity** at the commanded level;
3. integrate through the summed gravity field;
4. end where the radius reaches the departure handover ceiling, `1.02 × SOI`;
5. hand the burn's end state to the existing departure burn, which then matches
   the coast exactly as it does on the ballistic path.

It was one `FiniteBurnArc`, so the route legend drew it as a fixed burn, the
flight report called it a **Powered climb**, and the autopilot flew it through
the same arc path it already handles. The plan was certified full-field,
measured, and gated by the same 1 km / 1 m/s chain.

# Why the ballistic model fails at a giant

The break is a quintic that matches position, velocity, and acceleration at both
ends. Its commanded thrust must at least cancel the local gravity plus the
acceleration the curve needs. At Jupiter the local gravity alone is twice the 1 g
drive, so the peak never falls to the commanded level however long the break is
given: the solve walks to its cap and returns no crossing. That is the honest
`CoastRefusal.Thrust`, not a missing escape conic and not a split-grid fault.

A prograde spiral does not need the drive to cancel gravity. Raising the speed
raises the centrifugal term `v²/r`; once the speed is above circular the net
radial acceleration turns outward and the ship spirals out. The drive supplies
the speed change, and the planet's own rotation of the velocity does the lifting.
That is why one continuous burn can leave a well the break cannot break out of.

# Selection

The powered climb was tried **only after the ballistic climb refused for want of
thrust**, and only when all of these held:

* the refusal was the over-thrust case, not a time budget: the break solve did
  not cross the drive at any duration, and a longer break would not cross
  either;
* the drive was **weaker than the local gravity at the ship's parking radius**,
  `GM / r² > a` — the measured condition that makes the break impossible;
* the commanded level was **1 g or above**. This was a scope gate, not a physics
  gate: at 0.3 g the spiral would also fly, but the 0.3 g matrix reaches Venus,
  Saturn, Uranus and Neptune with its measured 1 g retry, and offering the
  climb there would move those plots. Jupiter stayed refused at 0.3 g.

Every body the break could lift kept the shipped departure unchanged. A body
whose local gravity was below the drive never entered the second model; a station
departure never did either, because its hold orbit sits in a weak field.

The ballistic path stayed in place beside it. The refusal it returned was
unchanged, and a diagnostic or a test could switch the second model off to
measure it. Phase 1 then removed both the climb and the level gate; the
[spiral departure](/simulation/spiral-departure.md) runs at the plan's level.

# The burn law and the endpoint

The finite burn is the profile's usual fixed-thrust arc: constant magnitude at
the commanded level, prograde along the velocity relative to the departure body.
The thrust direction is the velocity, so it is not a free attitude the solver
steers; the only unknown is the **duration**.

The duration is the radius crossing. The seed is the kinematic two-phase
estimate — thrust to escape speed, then accelerate out to the ceiling — and each
correction reads the end state's own outward speed, so the solve moves the
crossing by roughly its residual. The crossing is a band rather than a point at
a giant's scale: the radius grows by millions of metres per integration step, so
the solve accepts a crossing inside **0.2%** of the ceiling (about 100,000 km at
Jupiter's 49.2-million-km ceiling). The burn never stops short of the ceiling.

The **commanded level is the peak by construction**. A `FiniteBurnArc`'s
acceleration is the gravity plus the thrust; the plan's measurement subtracts
the same gravity, so the reported peak is exactly the commanded acceleration.
The integrated delta-v is exactly `a × T`.

The reported arc and the solve use the **same start state, duration, sample
count, and field**, so the arc's end state is the departure burn's start state
arithmetically, and the climb-to-burn seam closes structurally. The departure
burn then runs its usual pinned solve: a fixed inertial direction and duration
that end on the coast's departure velocity. A powered climb leaves the well much
faster than a conic, so the departure burn's seed is the velocity change from the
climb's own end state to the coast; the ballistic path keeps its old scalar seed.

# Limits

* **The climb is expensive.** Continuous thrust all the way through the sphere
  of influence spends far more delta-v than a ballistic escape. Measured at the
  epoch from Jupiter's conic parking orbit at 1 g, `Jupiter → Earth` at 200 d
  spends **1,936.5 km/s** in eight arcs, of which the climb is about
  **960 km/s**; the same route refuses on the ballistic path. The model is
  physical for a torch ship and not fuel-optimal, which is the profile's standing
  trade.
* **It is not an optimal-control answer.** The thrust stays prograde for the
  whole climb. A steering law that turned the burn toward the transfer earlier
  would spend less; that is future work, not this model.
* **One model, one level.** The climb is a single burn at the plan's level. A
  level change, a coast inside the well, or a multi-burn spiral is not
  represented.
* **It applies after a refusal.** It never runs on the successful path, so it
  cannot move a plan the ballistic break already builds.
* **0.3 g stayed refused at Jupiter until Phase 1 removed the gate.** See the
  level gate above.

# Measured at the epoch

JD 2461359.5, conic capture, from Jupiter's conic parking orbit at 1 g, in the
plain .NET harness. `Jupiter → Earth`, 200 d:

| Quantity | Before (ballistic only) | After (powered climb) |
|---|---|---|
| Verdict | refused `Thrust`, break bounded to 0.07364 d | **feasible**, 200.00000 d |
| Delta-v | — | **1,936,522.2 m/s** |
| Peak | — | **9.7000 m/s²** |
| Arcs | — | **8** (climb, departure burn, coast, approach, brake, three-arc conic capture) |
| Clearance | — | **319 km** |
| Climb | — | **98,986.4 s (1.1457 d)**, ends at the 1.02 × SOI ceiling |

The climb's measured profile is the **After (powered climb)** column above; the
spiral replacement is pinned by
`BurnCoastBurnTripPlannerTests.AJupiterDepartureAtOneGPlotsACertifiedSpiralDeparture`.
The ballistic refusal is pinned beside it by
`TheBallisticDepartureStillRefusesAtJupiter`, with the second model switched off.
The 400 d probe refuses on the short-way geometry (a 49.4° retrograde arc), not
on the departure.

The reasoning is in [ADR-030](/decisions/adr-030-powered-climb.md); the
measurement and the matrix are in [Planning
performance](/technical/planning-performance.md#the-powered-climb-2026-11-28).
